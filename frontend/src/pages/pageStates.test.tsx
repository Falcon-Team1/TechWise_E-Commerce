import { act } from 'react';
import type { ReactElement } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { clearSession, saveSession } from '../lib/auth/session';
import { AssetPage } from './AssetPage';
import { CartPage } from './CartPage';
import { CompatibilityPage } from './CompatibilityPage';
import { CreditsPage } from './CreditsPage';
import { DesignSystemPage } from './DesignSystemPage';
import { DiagnosticsPage } from './DiagnosticsPage';
import { HomePage } from './HomePage';
import { LandingPage } from './LandingPage';
import { ListingPage } from './ListingPage';
import { MarketPage } from './MarketPage';
import { NotFoundPage } from './NotFoundPage';
import { OnboardingPage } from './OnboardingPage';
import { OrdersPage } from './OrdersPage';
import { OwnPage } from './OwnPage';
import { ProductPage } from './ProductPage';
import { ProductTruthPage } from './ProductTruthPage';
import { ReviewCasePage } from './ReviewCasePage';
import { ReviewerQueuePage } from './ReviewerQueuePage';
import { SellPage } from './SellPage';
import { SignInPage } from './SignInPage';

(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

let container: HTMLDivElement;
let root: Root;

const customer = {
  accessToken: 'phase10-test-token',
  expiresAtUtc: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
  user: {
    userId: '22222222-2222-2222-2222-222222222222',
    email: 'phase10@techwise.test',
    displayName: 'Phase Ten',
    roles: ['Customer'],
  },
};

const reviewer = {
  ...customer,
  user: { ...customer.user, roles: ['Reviewer'] },
};

async function render(
  routePath: string,
  path: string,
  page: ReactElement,
): Promise<string> {
  container = document.createElement('div');
  document.body.appendChild(container);
  root = createRoot(container);

  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path={routePath} element={page} />
        </Routes>
      </MemoryRouter>,
    );
  });

  for (let index = 0; index < 4; index += 1) {
    await act(async () => {
      await new Promise((resolve) => setTimeout(resolve, 0));
    });
  }

  return container.textContent ?? '';
}

afterEach(async () => {
  if (root) {
    await act(async () => {
      root.unmount();
    });
  }

  container?.remove();
  vi.unstubAllGlobals();
  clearSession();
  document.body.innerHTML = '';
});

function stubResponse(status: number, body: unknown = { status, code: 'test_error', title: 'Test error' }) {
  vi.stubGlobal(
    'fetch',
    vi.fn(async () =>
      new Response(JSON.stringify(body), {
        status,
        headers: { 'Content-Type': 'application/problem+json' },
      }),
    ),
  );
}

function stubPending() {
  vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>(() => undefined)));
}

function stubEmpty() {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL) => {
      const url = typeof input === 'string' ? input : input instanceof URL ? input.toString() : input.url;
      const body = url.includes('/catalog/products')
        ? { items: [], total: 0, page: 1, pageSize: 40 }
        : [];

      return new Response(JSON.stringify(body), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    }),
  );
}

describe('page state coverage', () => {
  const publicSurfaces: [string, string, string, ReactElement][] = [
    ['landing', '/', '/', <LandingPage />],
    ['onboarding', '/onboarding', '/onboarding', <OnboardingPage />],
    ['home', '/home', '/home', <HomePage />],
    ['market', '/market', '/market', <MarketPage />],
    ['listing', '/market/:listingId', '/market/listing-1', <ListingPage />],
    ['product', '/product/:id', '/product/laptop-1', <ProductPage />],
    ['product truth', '/product/:id/truth', '/product/laptop-1/truth', <ProductTruthPage />],
    ['compatibility', '/compatibility', '/compatibility', <CompatibilityPage />],
    ['credits', '/credits', '/credits', <CreditsPage />],
    ['not found', '/404', '/404', <NotFoundPage />],
    ['sign in', '/sign-in', '/sign-in', <SignInPage />],
    ['design system', '/design-system', '/design-system', <DesignSystemPage />],
    ['diagnostics', '/diagnostics', '/diagnostics', <DiagnosticsPage />],
  ];

  const authSurfaces: [string, string, string, ReactElement][] = [
    ['asset', '/own/:assetId', '/own/asset-1', <AssetPage />],
    ['cart', '/cart', '/cart', <CartPage />],
    ['orders', '/orders', '/orders', <OrdersPage />],
    ['own', '/own', '/own', <OwnPage />],
    ['sell', '/sell/new', '/sell/new', <SellPage />],
    ['reviewer queue', '/review', '/review', <ReviewerQueuePage />],
    ['review case', '/review/:listingId', '/review/listing-1', <ReviewCasePage />],
  ];

  it.each(publicSurfaces)('renders the %s page without a session', async (_name, routePath, path, page) => {
    stubResponse(500);

    const text = await render(routePath, path, page);

    expect(text.trim().length).toBeGreaterThan(0);
    expect(text).not.toContain('Loading page…');
  });

  it.each(authSurfaces)('shows the sign-in gate for the %s page', async (_name, routePath, path, page) => {
    stubResponse(401);

    const text = await render(routePath, path, page);

    expect(text).toContain('Sign in');
  });

  it.each(publicSurfaces.filter(([name]) =>
    ['home', 'market', 'listing', 'product', 'product truth'].includes(name),
  ))('shows an error state with retry for the %s page', async (_name, routePath, path, page) => {
    stubResponse(500);

    const text = await render(routePath, path, page);

    expect(text).toContain('Try again');
  });

  const signedInErrorSurfaces: [string, string, string, ReactElement, typeof customer][] = [
    ['cart', '/cart', '/cart', <CartPage />, customer],
    ['orders', '/orders', '/orders', <OrdersPage />, customer],
    ['own', '/own', '/own', <OwnPage />, customer],
    ['sell', '/sell/new', '/sell/new', <SellPage />, customer],
    ['asset', '/own/:assetId', '/own/asset-1', <AssetPage />, customer],
    ['reviewer queue', '/review', '/review', <ReviewerQueuePage />, reviewer],
    ['review case', '/review/:listingId', '/review/listing-1', <ReviewCasePage />, reviewer],
  ];

  it.each(signedInErrorSurfaces)(
    'shows an error state with retry for the signed-in %s page',
    async (_name, routePath, path, page, session) => {
      stubResponse(500);
      saveSession(session);

      const text = await render(routePath, path, page);

      expect(text).toContain('Try again');
    },
  );

  const emptySurfaces: [string, string, string, ReactElement, typeof customer][] = [
    ['market', '/market', '/market', <MarketPage />, customer],
    ['orders', '/orders', '/orders', <OrdersPage />, customer],
    ['own', '/own', '/own', <OwnPage />, customer],
    ['sell', '/sell/new', '/sell/new', <SellPage />, customer],
    ['reviewer queue', '/review', '/review', <ReviewerQueuePage />, reviewer],
  ];

  it.each(emptySurfaces)('renders the %s page with an empty collection', async (_name, routePath, path, page, session) => {
    stubEmpty();
    saveSession(session);

    const text = await render(routePath, path, page);

    expect(text.trim().length).toBeGreaterThan(0);
    expect(text).not.toContain('Try again');
  });

  const loadingSurfaces: [string, string, string, ReactElement, typeof customer][] = [
    ['market', '/market', '/market', <MarketPage />, customer],
    ['orders', '/orders', '/orders', <OrdersPage />, customer],
    ['own', '/own', '/own', <OwnPage />, customer],
    ['sell', '/sell/new', '/sell/new', <SellPage />, customer],
    ['asset', '/own/:assetId', '/own/asset-1', <AssetPage />, customer],
  ];

  it.each(loadingSurfaces)('shows a loading state for the %s page', async (_name, routePath, path, page, session) => {
    stubPending();
    saveSession(session);

    const text = await render(routePath, path, page);

    expect(text.toLowerCase()).toContain('loading');
  });
});
