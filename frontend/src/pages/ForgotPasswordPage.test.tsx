import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ForgotPasswordPage } from './ForgotPasswordPage';

// React 19's act() needs the test environment flag when there is no test renderer.
(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

async function flush(): Promise<void> {
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0));
    await Promise.resolve();
  });
}

function changeInput(input: HTMLInputElement, value: string) {
  const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set;
  act(() => {
    setter?.call(input, value);
    input.dispatchEvent(new Event('input', { bubbles: true }));
  });
}

async function renderForgot(stub: (body: unknown) => Response) {
  const bodies: unknown[] = [];

  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input);

      if (!url.includes('/api/v1/auth/password-reset/request')) {
        throw new Error(`Unexpected request: ${init?.method ?? 'GET'} ${url}`);
      }

      const body = init?.body ? JSON.parse(String(init.body)) : null;
      bodies.push(body);
      return stub(body);
    }),
  );

  const container = document.createElement('div');
  document.body.appendChild(container);
  const root: Root = createRoot(container);

  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={['/forgot-password']}>
        <ForgotPasswordPage />
      </MemoryRouter>,
    );
  });
  await flush();

  return {
    container,
    bodies,
    cleanup: async () => {
      await act(async () => {
        root.unmount();
      });
      container.remove();
    },
  };
}

afterEach(() => {
  vi.unstubAllGlobals();
  document.body.innerHTML = '';
});

describe('ForgotPasswordPage', () => {
  it('shows the same neutral confirmation for an accepted request', async () => {
    const { container, bodies, cleanup } = await renderForgot(() =>
      jsonResponse(
        {
          status: 'accepted',
          message: 'If an account exists for that address, a password reset link has been sent.',
        },
        202,
      ),
    );

    const email = container.querySelector<HTMLInputElement>('input[type="email"]');
    expect(email).not.toBeNull();
    changeInput(email!, 'shopper@techwise.test');

    const submit = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Send reset link'),
    );
    expect(submit).not.toBeNull();

    await act(async () => {
      submit!.click();
    });
    await flush();
    await flush();

    expect(bodies).toEqual([{ email: 'shopper@techwise.test' }]);
    expect(container.textContent).toContain('Check your email');
    expect(container.textContent).toContain('If an account exists for that address');
    // The page never claims an account was found.
    expect(container.textContent).not.toContain('We sent a link to');
    expect(container.textContent).toContain('development mail sender');

    await cleanup();
  });

  it('validates the address locally before calling the API', async () => {
    const { container, bodies, cleanup } = await renderForgot(() =>
      jsonResponse({ status: 'accepted' }, 202),
    );

    const email = container.querySelector<HTMLInputElement>('input[type="email"]');
    changeInput(email!, 'not-an-email');

    const submit = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Send reset link'),
    );

    await act(async () => {
      submit!.click();
    });

    expect(bodies.length).toBe(0);
    expect(container.textContent).toContain('Enter a valid email address.');

    await cleanup();
  });
});
