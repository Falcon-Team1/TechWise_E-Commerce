import { renderToString } from 'react-dom/server';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { AppRoutes } from './routes';

function renderAt(path: string): string {
  return renderToString(
    <MemoryRouter initialEntries={[path]}>
      <AppRoutes />
    </MemoryRouter>,
  );
}

describe('route rendering smoke tests', () => {
  it('renders the public landing as the normal entry, separate from the storefront', () => {
    const html = renderAt('/landing');

    expect(html).toContain('Know what you buy');
    expect(html).toContain('Describe what you need');
    expect(html).toContain('Seven stages, one continuous record');
    expect(html).toContain('Open the storefront');
    expect(html).not.toContain('Shop by category');
    expect(html).not.toContain('Continue to TechWise');
  });

  it('does not render a splash handoff for the legacy splash path', () => {
    const html = renderAt('/splash');

    expect(html).not.toContain('Know what you buy');
    expect(html).not.toContain('Continue');
  });

  it('renders the onboarding route with progress and navigation', () => {
    const html = renderAt('/onboarding');

    expect(html).toContain('Find products the way you think');
    expect(html).toContain('Step 1 of 4');
    expect(html).toContain('Next');
    expect(html).toContain('Skip');
  });

  it('renders the e-commerce home with the shell', () => {
    const html = renderAt('/home');

    expect(html).toContain('Find the product that fits the way you actually work');
    expect(html).not.toContain('Shop by category');
    expect(html).toContain('Recommended');
    expect(html).toContain('Top rated');
    expect(html).toContain('All Products');
    expect(html).toContain('Skip to main content');
    expect(html).not.toContain('Popular right now');
  });

  it('renders the catalogue surface with category filtering', () => {
    const html = renderAt('/hardware');

    expect(html).toContain('All products');
    expect(html).toContain('Maximum price');
    expect(html).not.toContain('not open yet');
  });

  it('renders the product truth page for a dynamic product route', () => {
    const html = renderAt('/product/p-123/truth');

    expect(html).toContain('Product truth layer');
    expect(html).toContain('Understand');
  });

  it('renders the comparison page with its inline decision entry point', () => {
    const html = renderAt('/compare');

    expect(html).toContain('Compare on recorded facts');
    expect(html).toContain('Select at least two products');
    expect(html).not.toContain('Your comparison');
    expect(html).not.toContain('Decision snapshot');
    expect(html).not.toContain('not open yet');
    expect(html).not.toContain('Open decision workspace');
  });

  it('does not render a standalone decision workspace for legacy paths', () => {
    const html = renderAt('/decision');

    expect(html).not.toContain('Purchase decision workspace');
    expect(html).not.toContain('Deterministic by construction');
  });

  it('renders the data sources page', () => {
    const html = renderAt('/credits');

    expect(html).toContain('Where the catalogue comes from');
  });

  it('guards the order history for signed-out visitors', () => {
    const html = renderAt('/orders');

    expect(html).toContain('Sign in to see your orders');
  });

  it('guards the reviewer console for signed-out visitors', () => {
    const html = renderAt('/review');

    expect(html).toContain('Sign in to open the reviewer console');
    expect(html).not.toContain('Awaiting platform action');
  });

  it('renders the explicit 404 route', () => {
    expect(renderAt('/404')).toContain('This page does not exist');
  });

  it('renders the not-found fallback for an unknown route', () => {
    const html = renderAt('/definitely-not-a-route');

    expect(html).toContain('This page does not exist');
    expect(html).toContain('/definitely-not-a-route');
  });

  it('renders the design system and diagnostics surfaces in development', () => {
    expect(renderAt('/design-system')).toContain('The TechWise design language, rebuilt as React');
    expect(renderAt('/diagnostics')).toContain('API diagnostics');
  });
});
