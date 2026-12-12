import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { clearSession, getSession, saveSession } from '../lib/auth/session';
import { ResetPasswordPage } from './ResetPasswordPage';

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

interface Call {
  url: string;
  method: string;
  body: unknown;
}

async function renderReset(entry: string, stub: (call: Call) => Response) {
  const calls: Call[] = [];

  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const call: Call = {
        url: String(input),
        method: init?.method ?? 'GET',
        body: init?.body ? JSON.parse(String(init.body)) : null,
      };
      calls.push(call);
      return stub(call);
    }),
  );

  const container = document.createElement('div');
  document.body.appendChild(container);
  const root: Root = createRoot(container);

  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={[entry]}>
        <ResetPasswordPage />
      </MemoryRouter>,
    );
  });
  await flush();
  await flush();

  return {
    container,
    calls,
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
  clearSession();
  document.body.innerHTML = '';
});

describe('ResetPasswordPage', () => {
  it('refuses an expired link instead of accepting a password it cannot save', async () => {
    const { container, cleanup } = await renderReset('/reset-password?token=stale', () =>
      jsonResponse({ isValid: false, expiresAtUtc: null }),
    );

    expect(container.textContent).toContain('expired or was already used');
    expect(container.querySelector('form')).toBeNull();
    expect(container.textContent).toContain('Request a new link');

    await cleanup();
  });

  it('changes the password through the API, clears the local session and reports success', async () => {
    saveSession({
      accessToken: 'expiring-token',
      expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
      refreshToken: 'refresh-token',
      refreshTokenExpiresAtUtc: new Date(Date.now() + 86_400_000).toISOString(),
      user: {
        userId: '11111111-1111-1111-1111-111111111111',
        email: 'phase7@techwise.test',
        displayName: 'Phase Seven',
        roles: ['Customer'],
      },
    });

    const { container, calls, cleanup } = await renderReset(
      '/reset-password?token=valid-token',
      (call) => {
        if (call.url.includes('/password-reset/validate')) {
          return jsonResponse({
            isValid: true,
            expiresAtUtc: new Date(Date.now() + 600_000).toISOString(),
          });
        }

        if (call.url.includes('/password-reset/complete')) {
          return new Response(null, { status: 204 });
        }

        throw new Error(`Unexpected request: ${call.method} ${call.url}`);
      },
    );

    const inputs = Array.from(container.querySelectorAll<HTMLInputElement>('input[autocomplete="new-password"]'));
    expect(inputs.length).toBe(2);

    changeInput(inputs[0]!, 'NewPassword123');
    changeInput(inputs[1]!, 'NewPassword123');

    const save = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Save new password'),
    );
    expect(save).not.toBeNull();

    await act(async () => {
      save!.click();
    });
    await flush();
    await flush();

    const complete = calls.find((call) => call.url.includes('/password-reset/complete'));
    expect(complete).toBeDefined();
    expect(complete!.method).toBe('POST');
    expect(complete!.body).toEqual({ token: 'valid-token', newPassword: 'NewPassword123' });

    expect(container.textContent).toContain('Password changed');
    expect(container.textContent).toContain('cannot be used again');
    expect(getSession()).toBeNull();

    await cleanup();
  });

  it('shows an honest incomplete-link state when no token is present', async () => {
    const { container, cleanup } = await renderReset('/reset-password', () => {
      throw new Error('No request should be made without a token.');
    });

    expect(container.textContent).toContain('This link is incomplete');

    await cleanup();
  });
});
