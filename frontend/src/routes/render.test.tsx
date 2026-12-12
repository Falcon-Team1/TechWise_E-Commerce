import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { clearSession } from '../lib/auth/session';
import { ThemeProvider } from '../features/theme/ThemeProvider';
import { AppRoutes } from './routes';

// React 19's act() needs the test environment flag when there is no test renderer.
(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

let container: HTMLDivElement;
let root: Root;

beforeEach(() => {
  clearSession();
  // Route pages are lazy-loaded, so the smoke tests render in jsdom and let the chunks resolve.
  // Data calls return a 404 problem response: the assertions below cover surface copy that does
  // not depend on live data, plus honest error states.
  vi.stubGlobal(
    'fetch',
    vi.fn(async () =>
      new Response(JSON.stringify({ status: 404, code: 'not_found', title: 'Not found' }), {
        status: 404,
        headers: { 'Content-Type': 'application/problem+json' },
      }),
    ),
  );
  container = document.createElement('div');
  document.body.appendChild(container);
  root = createRoot(container);
});

afterEach(async () => {
  await act(async () => {
    root.unmount();
  });
  container.remove();
  vi.unstubAllGlobals();
});

async function renderAt(path: string): Promise<string> {
  await act(async () => {
    root.render(
      <ThemeProvider>
        <MemoryRouter initialEntries={[path]}>
          <AppRoutes />
        </MemoryRouter>
      </ThemeProvider>,
    );
  });

  // Let lazy chunks import and useApiResource effects settle.
  for (let index = 0; index < 20; index += 1) {
    await act(async () => {
      await new Promise((resolve) => setTimeout(resolve, 10));
    });
  }

  return container.innerHTML;
}

describe('route rendering smoke tests', () => {
  it('renders the public landing as the normal entry, separate from the storefront', async () => {
    const html = await renderAt('/landing');

    expect(html).toContain('Know what you buy');
    expect(html).toContain('Describe what you need');
    expect(html).toContain('Seven stages, one continuous record');
    expect(html).toContain('Browse shop');
    expect(html).not.toContain('Shop by category');
    expect(html).not.toContain('Continue to TechWise');
  });

  it('redirects the legacy splash path to the landing page', async () => {
    const html = await renderAt('/splash');

    // The redirect is client-side, so after settling the landing content is what the visitor sees.
    expect(html).toContain('Know what you buy');
    expect(html).toContain('Browse shop');
    expect(html).not.toContain('Continue to TechWise');
  });

  it('redirects retired onboarding links to the landing page without the old wizard', async () => {
    const html = await renderAt('/onboarding');

    expect(html).toContain('Know what you buy');
    expect(html).toContain('Browse shop');
    expect(html).not.toContain('Step 1 of 4');
    expect(html).not.toContain('Skip');
  });

  it('renders the e-commerce home with the shell', async () => {
    const html = await renderAt('/home');

    expect(html).toContain('Find the product that fits the way you actually work');
    expect(html).not.toContain('Shop by category');
    expect(html).toContain('Recommended');
    expect(html).toContain('Top rated');
    expect(html).toContain('All Products');
    expect(html).toContain('Skip to main content');
    expect(html).not.toContain('Popular right now');
  });

  it('renders the catalogue surface with category filtering', async () => {
    const html = await renderAt('/hardware');

    expect(html).toContain('All products');
    expect(html).toContain('Category filters');
    expect(html).not.toContain('not open yet');
  });

  it('renders the product truth page for a dynamic product route', async () => {
    const html = await renderAt('/product/p-123/truth');

    expect(html).toContain('Product truth layer');
    expect(html).toContain('Understand');
  });

  it('renders the comparison page with its inline decision entry point', async () => {
    const html = await renderAt('/compare');

    expect(html).toContain('Compare on recorded facts');
    expect(html).toContain('Select at least two products');
    expect(html).not.toContain('Your comparison');
    expect(html).not.toContain('Decision snapshot');
    expect(html).not.toContain('not open yet');
    expect(html).not.toContain('Open decision workspace');
  });

  it('does not render a standalone decision workspace for legacy paths', async () => {
    const html = await renderAt('/decision');

    expect(html).not.toContain('Purchase decision workspace');
    expect(html).not.toContain('Deterministic by construction');
  });

  it('renders the data sources page', async () => {
    const html = await renderAt('/credits');

    expect(html).toContain('Where the catalogue comes from');
  });

  it('guards the order history for signed-out visitors', async () => {
    const html = await renderAt('/orders');

    expect(html).toContain('Sign in to see your orders');
  });

  it('guards the reviewer console for signed-out visitors', async () => {
    const html = await renderAt('/review');

    expect(html).toContain('Sign in to open the reviewer console');
    expect(html).not.toContain('Awaiting platform action');
  });

  it('renders the explicit 404 route', async () => {
    expect(await renderAt('/404')).toContain('This page does not exist');
  });

  it('renders the not-found fallback for an unknown route', async () => {
    const html = await renderAt('/definitely-not-a-route');

    expect(html).toContain('This page does not exist');
    expect(html).toContain('/definitely-not-a-route');
  });

  it('renders the development design system and diagnostics surfaces', async () => {
    expect(await renderAt('/design-system')).toContain('The TechWise design language, rebuilt as React');
    expect(await renderAt('/diagnostics')).toContain('API diagnostics');
  });
});
