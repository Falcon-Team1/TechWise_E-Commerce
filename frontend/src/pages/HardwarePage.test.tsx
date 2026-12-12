import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { clearSession, saveSession } from '../lib/auth/session';
import { HardwarePage } from './HardwarePage';

// React 19's act() needs the test environment flag when there is no test renderer.
(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

function jsonResponse(body: unknown) {
  return new Response(JSON.stringify(body), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  });
}

const categories = [
  {
    categoryCode: 'books',
    name: 'Books',
    productCount: 0,
    capabilities: { supportsCompatibility: false },
  },
  {
    categoryCode: 'laptops',
    name: 'Laptops',
    productCount: 8,
    capabilities: { supportsCompatibility: true },
  },
];

function metadata(categoryCode: string, categoryName: string) {
  return {
    categoryCode,
    categoryName,
    brands: [],
    minPrice: null,
    maxPrice: null,
    priceOptions: [],
    facets: [],
  };
}

const laptopsPage = {
  items: [
    {
      product: {
        productId: 'laptop-1',
        name: 'ThinkPad X1 Test Laptop',
        brand: 'Lenovo',
        modelNumber: 'TEST-X1',
        categoryCode: 'laptops',
        categoryName: 'Laptops',
        referencePrice: 1299,
        currencyCode: 'GBP',
        keySpecs: [],
        reviews: { count: 0, averageRating: null },
        images: [],
      },
      matchScore: 1,
      matchReasons: [],
    },
  ],
  total: 1,
  page: 1,
  pageSize: 12,
};

function stubCatalogueApi(categoryCode: string) {
  const fetchMock = vi.fn(async (input: RequestInfo | URL) => {
    const url = String(input);

    if (url.startsWith('/api/v1/catalog/categories')) {
      return jsonResponse(categories);
    }

    if (url.startsWith('/api/v1/catalog/filter-metadata')) {
      return jsonResponse(
        categoryCode === 'books'
          ? metadata('books', 'Books')
          : metadata('laptops', 'Laptops'),
      );
    }

    if (url.startsWith('/api/v1/catalog/products')) {
      return jsonResponse(
        categoryCode === 'books'
          ? { items: [], total: 0, page: 1, pageSize: 12 }
          : laptopsPage,
      );
    }

    throw new Error(`Unexpected request in HardwarePage test: ${url}`);
  });

  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

async function flush(): Promise<void> {
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0));
    await Promise.resolve();
  });
}

async function renderHardware(entry: string) {
  const container = document.createElement('div');
  document.body.appendChild(container);
  const root: Root = createRoot(container);

  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={[entry]}>
        <HardwarePage />
      </MemoryRouter>,
    );
  });
  await flush();
  await flush();

  return {
    container,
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

describe('HardwarePage category states', () => {
  it('renders the explicit empty-category message instead of an error or endless spinner', async () => {
    stubCatalogueApi('books');
    const { container, cleanup } = await renderHardware('/hardware?category=books');

    expect(container.textContent).toContain('No products have been imported for this category yet');
    expect(container.textContent).toContain(
      'stays empty rather than being filled with placeholders',
    );
    expect(container.textContent).toContain('Books');
    expect(container.textContent).not.toContain('Loading products…');
    expect(container.textContent).not.toContain('Something went wrong');

    await cleanup();
  });

  it('renders products for a populated electronics category', async () => {
    stubCatalogueApi('laptops');
    const { container, cleanup } = await renderHardware('/hardware?category=laptops');

    expect(container.textContent).toContain('ThinkPad X1 Test Laptop');
    expect(container.textContent).toContain('Lenovo');
    expect(container.textContent).toContain('1 product');
    expect(container.textContent).not.toContain('No products have been imported for this category yet');
    expect(container.textContent).not.toContain('Loading products…');

    await cleanup();
  });
});

function facetedLaptopMetadata() {
  return {
    categoryCode: 'laptops',
    categoryName: 'Laptops',
    brands: ['Lenovo', 'HP'],
    minPrice: 900,
    maxPrice: 3200,
    priceOptions: [1000, 2000, 3000],
    facets: [
      {
        attributeCode: 'ram_gb',
        displayName: 'RAM',
        kind: 'number',
        dataType: 'number',
        unit: 'GB',
        min: 16,
        max: 32,
        values: [],
        facetType: 'Range',
      },
      {
        attributeCode: 'processor',
        displayName: 'Processor',
        kind: 'text',
        dataType: 'enum',
        unit: null,
        min: null,
        max: null,
        values: [
          { value: 'Intel Core i7', count: 3 },
          { value: 'AMD Ryzen 7', count: 2 },
        ],
        facetType: 'MultiSelect',
      },
    ],
  };
}

function stubFacetedCatalogueApi() {
  const fetchMock = vi.fn(async (input: RequestInfo | URL) => {
    const url = String(input);

    if (url.startsWith('/api/v1/catalog/categories')) {
      return jsonResponse(categories);
    }

    if (url.startsWith('/api/v1/catalog/filter-metadata')) {
      return jsonResponse(facetedLaptopMetadata());
    }

    if (url.startsWith('/api/v1/catalog/products')) {
      return jsonResponse(laptopsPage);
    }

    throw new Error(`Unexpected request in HardwarePage filter test: ${url}`);
  });

  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

function SearchProbe() {
  const location = useLocation();
  return <output data-testid="search">{location.search}</output>;
}

function changeInput(input: HTMLInputElement, value: string) {
  const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set;
  act(() => {
    setter?.call(input, value);
    input.dispatchEvent(new Event('input', { bubbles: true }));
  });
}

function changeSelect(input: HTMLSelectElement, value: string) {
  const setter = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value')?.set;
  act(() => {
    setter?.call(input, value);
    input.dispatchEvent(new Event('change', { bubbles: true }));
  });
}

async function renderFacetedHardware(entry: string) {
  const container = document.createElement('div');
  document.body.appendChild(container);
  const root: Root = createRoot(container);

  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={[entry]}>
        <HardwarePage />
        <SearchProbe />
      </MemoryRouter>,
    );
  });
  await flush();
  await flush();

  const search = () =>
    new URLSearchParams(container.querySelector('[data-testid="search"]')?.textContent ?? '');

  return {
    container,
    search,
    cleanup: async () => {
      await act(async () => {
        root.unmount();
      });
      container.remove();
    },
  };
}

function checkboxByText(container: HTMLElement, text: string): HTMLInputElement {
  const match = Array.from(container.querySelectorAll<HTMLInputElement>('input[type="checkbox"]'))
    .find((input) => input.closest('label')?.textContent?.includes(text));

  if (!match) {
    throw new Error(`No checkbox labelled ${text}`);
  }

  return match;
}

describe('HardwarePage filter URL synchronisation', () => {
  it('writes a brand selection to the URL and shows a removable chip', async () => {
    const fetchMock = stubFacetedCatalogueApi();
    const { container, search, cleanup } = await renderFacetedHardware('/hardware?category=laptops');

    act(() => checkboxByText(container, 'Lenovo').click());
    await flush();
    await flush();

    expect(search().getAll('brand')).toEqual(['Lenovo']);
    expect(container.textContent).toContain('Brand: Lenovo');
    expect(fetchMock.mock.calls.some(([input]) => {
      const url = String(input);
      return url.startsWith('/api/v1/catalog/products') && url.includes('brand=Lenovo');
    })).toBe(true);

    await cleanup();
  });

  it('writes a numeric range to the URL and renders a readable chip', async () => {
    stubFacetedCatalogueApi();
    const { container, search, cleanup } = await renderFacetedHardware('/hardware?category=laptops');

    const minInput = container.querySelector<HTMLInputElement>('input[aria-label="RAM minimum"]');
    expect(minInput).not.toBeNull();
    changeInput(minInput!, '24');
    await flush();
    await flush();

    expect(search().getAll('attr')).toEqual(['ram_gb:min:24']);
    expect(container.textContent).toContain('RAM: ≥ 24 GB');

    await cleanup();
  });

  it('writes a strict comparison operator to the URL and chip', async () => {
    stubFacetedCatalogueApi();
    const { container, search, cleanup } = await renderFacetedHardware('/hardware?category=laptops');

    const input = container.querySelector<HTMLInputElement>('input[aria-label="RAM minimum"]');
    expect(input).not.toBeNull();
    changeInput(input!, '16');
    await flush();
    await flush();

    const operator = container.querySelector<HTMLSelectElement>('select[aria-label="RAM operator"]');
    expect(operator).not.toBeNull();
    changeSelect(operator!, 'gt');
    await flush();
    await flush();

    expect(search().getAll('attr')).toEqual(['ram_gb:gt:16']);
    expect(container.textContent).toContain('RAM: > 16 GB');

    await cleanup();
  });

  it('writes two values of one enum attribute as two OR tokens', async () => {
    stubFacetedCatalogueApi();
    const { container, search, cleanup } = await renderFacetedHardware('/hardware?category=laptops');

    act(() => checkboxByText(container, 'Intel Core i7').click());
    await flush();
    act(() => checkboxByText(container, 'AMD Ryzen 7').click());
    await flush();
    await flush();

    expect(search().getAll('attr')).toEqual([
      'processor:eq:Intel Core i7',
      'processor:eq:AMD Ryzen 7',
    ]);
    expect(container.textContent).toContain('Processor: = Intel Core i7');
    expect(container.textContent).toContain('Processor: = AMD Ryzen 7');

    await cleanup();
  });

  it('clears every filter and keeps only the selected category', async () => {
    stubFacetedCatalogueApi();
    const { container, search, cleanup } = await renderFacetedHardware(
      '/hardware?category=laptops&brand=Lenovo&attr=ram_gb:min:24',
    );

    const clear = Array.from(container.querySelectorAll('button'))
      .find((button) => button.textContent?.startsWith('Clear filters'));
    expect(clear).toBeDefined();

    act(() => clear!.click());
    await flush();
    await flush();

    expect(search().toString()).toBe('category=laptops');
    expect(container.textContent).not.toContain('Brand: Lenovo');

    await cleanup();
  });
});

describe('HardwarePage stored preferences', () => {
  it('applies the default category, saved preset and preferred currency once on arrival', async () => {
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

    const preferences = {
      defaultCategoryCode: 'laptops',
      preferredCurrencyCode: 'EGP',
      filterPresets: [{ categoryCode: 'laptops', query: 'brand=Lenovo&attr=ram_gb:min:16' }],
      onboardingCompleted: true,
      theme: 'light',
      emailNotificationsEnabled: false,
      locale: null,
      updatedAt: '2026-12-09T00:00:00.000Z',
    };

    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input);

        if (url.startsWith('/api/v1/me/preferences')) {
          return jsonResponse(preferences);
        }

        if (url.startsWith('/api/v1/catalog/categories')) {
          return jsonResponse(categories);
        }

        if (url.startsWith('/api/v1/catalog/filter-metadata')) {
          return jsonResponse(facetedLaptopMetadata());
        }

        if (url.startsWith('/api/v1/catalog/products')) {
          return jsonResponse(laptopsPage);
        }

        throw new Error(`Unexpected request in HardwarePage preferences test: ${url}`);
      }),
    );

    const { container, search, cleanup } = await renderFacetedHardware('/hardware');
    await flush();

    expect(search().get('category')).toBe('laptops');
    expect(search().getAll('attr')).toContain('ram_gb:min:16');
    expect(search().getAll('brand')).toEqual(['Lenovo']);
    expect(search().get('currency')).toBe('EGP');
    expect(container.textContent).toContain('Currency: EGP');

    await cleanup();
  });
});
