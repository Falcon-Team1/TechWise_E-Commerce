import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { clearSession, saveSession } from '../lib/auth/session';
import { setCompareEntries } from '../features/shop/compareStore';
import { ComparePage } from './ComparePage';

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

const entries = [
  { productId: 'p-1', name: 'Falcon Strike 15', brand: 'Falcon', categoryCode: 'laptops' },
  { productId: 'p-2', name: 'Nexus Pro 16', brand: 'Nexus', categoryCode: 'laptops' },
];

const comparison = {
  products: entries.map((entry, index) => ({
    productId: entry.productId,
    name: entry.name,
    brand: entry.brand,
    modelNumber: index === 0 ? 'FS15-4060' : 'NP16-4070',
    categoryCode: 'laptops',
    categoryName: 'Laptops',
    referencePrice: index === 0 ? 42000 : 65000,
    currencyCode: 'EGP',
    reviewCount: 0,
    averageRating: null,
    verifiedFactCount: 0,
    unsourcedFactCount: 0,
    containsDemoData: true,
    images: [],
  })),
  attributes: [],
  notices: [],
};

afterEach(() => {
  vi.unstubAllGlobals();
  clearSession();
  setCompareEntries([]);
  document.body.innerHTML = '';
});

describe('ComparePage saved comparisons', () => {
  it('offers Save comparison to a signed-in shopper and posts the shortlist', async () => {
    saveSession({
      accessToken: 'phase6-test-token',
      expiresAtUtc: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
      user: {
        userId: '11111111-1111-1111-1111-111111111111',
        email: 'phase6@techwise.test',
        displayName: 'Phase Six',
        roles: ['Customer'],
      },
    });
    setCompareEntries(entries);

    const calls: Array<{ url: string; method: string; body: unknown }> = [];

    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
        const call = {
          url: String(input),
          method: init?.method ?? 'GET',
          body: init?.body ? JSON.parse(String(init.body)) : null,
        };
        calls.push(call);

        if (call.url.startsWith('/api/v1/compare')) {
          return jsonResponse(comparison);
        }

        if (call.url.startsWith('/api/v1/catalog/filter-metadata')) {
          return jsonResponse({
            categoryCode: 'laptops',
            categoryName: 'Laptops',
            brands: [],
            minPrice: null,
            maxPrice: null,
            priceOptions: [],
            facets: [],
          });
        }

        if (call.url === '/api/v1/comparisons/saved' && call.method === 'POST') {
          return jsonResponse(
            {
              savedComparisonId: '22222222-2222-2222-2222-222222222222',
              name: (call.body as { name: string }).name,
              createdAt: '2026-12-09T01:00:00.000Z',
              products: entries,
            },
            201,
          );
        }

        throw new Error(`Unexpected request in ComparePage test: ${call.method} ${call.url}`);
      }),
    );

    const container = document.createElement('div');
    document.body.appendChild(container);
    const root: Root = createRoot(container);

    await act(async () => {
      root.render(
        <MemoryRouter initialEntries={['/compare']}>
          <ComparePage />
        </MemoryRouter>,
      );
    });
    await flush();
    await flush();

    const save = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Save comparison'),
    );
    expect(save).not.toBeNull();

    await act(async () => {
      save!.click();
    });

    const dialog = document.querySelector('[role="dialog"]');
    expect(dialog).not.toBeNull();
    expect(dialog!.textContent).toContain('Save this comparison');

    const nameInput = dialog!.querySelector<HTMLInputElement>('input[aria-label="Saved comparison name"]');
    expect(nameInput?.value).toBe('Laptops shortlist');

    const confirm = Array.from(dialog!.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Save comparison'),
    );
    expect(confirm).not.toBeNull();

    await act(async () => {
      confirm!.click();
    });
    await flush();
    await flush();

    const post = calls.find((call) => call.method === 'POST');
    expect(post).toBeDefined();
    expect(post!.body).toEqual({ name: 'Laptops shortlist', productIds: ['p-1', 'p-2'] });

    expect(container.textContent).toContain('Saved “Laptops shortlist” to your account.');

    await act(async () => {
      root.unmount();
    });
    container.remove();
  });

  it('asks an anonymous shopper to sign in instead of uploading the shortlist', async () => {
    clearSession();
    setCompareEntries(entries);

    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input);

        if (url.startsWith('/api/v1/compare')) {
          return jsonResponse(comparison);
        }

        if (url.startsWith('/api/v1/catalog/filter-metadata')) {
          return jsonResponse({
            categoryCode: 'laptops',
            categoryName: 'Laptops',
            brands: [],
            minPrice: null,
            maxPrice: null,
            priceOptions: [],
            facets: [],
          });
        }

        throw new Error(`Unexpected request in ComparePage test: ${url}`);
      }),
    );

    const container = document.createElement('div');
    document.body.appendChild(container);
    const root: Root = createRoot(container);

    await act(async () => {
      root.render(
        <MemoryRouter initialEntries={['/compare']}>
          <ComparePage />
        </MemoryRouter>,
      );
    });
    await flush();
    await flush();

    expect(container.textContent).toContain('Sign in to save');
    expect(container.textContent).not.toContain('Saved “');

    await act(async () => {
      root.unmount();
    });
    container.remove();
  });
});
