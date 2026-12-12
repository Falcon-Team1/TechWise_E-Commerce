import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { SearchPage } from './SearchPage';

// React 19's act() needs the test environment flag when there is no test renderer.
(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

function jsonResponse(body: unknown) {
  return new Response(JSON.stringify(body), {
    status: 200,
    headers: { 'Content-Type': 'application/json' },
  });
}

const interpreted = {
  rawText: 'laptop with at least 16GB RAM',
  requirements: {
    categoryCode: 'laptops',
    brand: null,
    queryText: null,
    minPrice: null,
    maxPrice: null,
    minRamGb: null,
    minStorageGb: null,
    minGpuTier: null,
    minResolutionWidth: null,
    minRefreshHz: null,
    minBatteryWh: null,
    maxWeightKg: null,
    requiresNoiseCancelling: null,
    attributeConstraints: [
      {
        attributeCode: 'ram_gb',
        minValue: 16,
        maxValue: null,
        booleanValue: null,
        isInferred: false,
        textValue: null,
        operator: null,
      },
    ],
  },
  interpretedTerms: [
    { term: 'laptops', meaning: 'category: Laptops' },
    { term: 'ram_gb: at least 16', meaning: 'required filter' },
  ],
  matchesNothing: true,
  explanation:
    'The AI interpreted the request. Every field was validated against the live catalogue before the SQL filter ran.',
};

function searchResponse(overrides: Record<string, unknown> = {}) {
  return {
    interpretation: interpreted,
    results: { items: [], total: 0, page: 1, pageSize: 20 },
    executedBy: 'ai-assisted+grounded-search',
    fallbackReason: null,
    ...overrides,
  };
}

async function flush(): Promise<void> {
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0));
    await Promise.resolve();
  });
}

async function renderSearch(entry: string) {
  const container = document.createElement('div');
  document.body.appendChild(container);
  const root: Root = createRoot(container);

  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={[entry]}>
        <SearchPage />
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
  document.body.innerHTML = '';
});

describe('SearchPage interpreted filters', () => {
  it('shows the interpretation, removes a requirement and reruns through the refine endpoint', async () => {
    const calls: Array<{ url: string; body: unknown }> = [];

    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
        const url = String(input);
        calls.push({ url, body: init?.body ? JSON.parse(String(init.body)) : null });

        if (url.startsWith('/api/v1/search/refine')) {
          return jsonResponse({
            interpretation: {
              ...interpreted,
              requirements: { ...interpreted.requirements, categoryCode: null, attributeConstraints: [] },
              interpretedTerms: [],
              matchesNothing: false,
              explanation: 'Filters were refined. Every remaining filter was executed by the same typed catalogue query.',
            },
            results: { items: [], total: 3, page: 1, pageSize: 20 },
            executedBy: 'ai-assisted+refined',
            fallbackReason: null,
          });
        }

        if (url.startsWith('/api/v1/search')) {
          return jsonResponse(searchResponse());
        }

        throw new Error(`Unexpected request in SearchPage test: ${url}`);
      }),
    );

    const { container, cleanup } = await renderSearch('/search?q=laptop%20with%2016GB%20RAM');

    expect(container.textContent).toContain('Interpreted as');
    expect(container.textContent).toContain('RAM GB');
    expect(container.textContent).toContain('Apply edited filters');
    expect(container.textContent).toContain('Nothing satisfies every requirement');

    const remove = container.querySelector<HTMLButtonElement>(
      'button[aria-label="Remove RAM GB requirement"]',
    );
    expect(remove).not.toBeNull();

    await act(async () => {
      remove!.click();
    });

    const clear = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Apply edited filters'),
    );
    expect(clear).not.toBeNull();

    await act(async () => {
      clear!.click();
    });
    await flush();
    await flush();

    expect(container.textContent).toContain('3 matching products');
    expect(container.textContent).toContain('No hard constraint is applied');

    const refine = calls.find((call) => call.url.startsWith('/api/v1/search/refine'));
    expect(refine).toBeDefined();
    expect(refine!.body).toMatchObject({
      aiInterpreted: true,
      requirements: { categoryCode: 'laptops', attributeConstraints: [] },
    });

    await cleanup();
  });

  it('explains why the deterministic parser ran instead of implying an AI interpretation', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input);

        if (url.startsWith('/api/v1/search')) {
          return jsonResponse(
            searchResponse({
              executedBy: 'deterministic-backend',
              fallbackReason: 'no-provider-key',
            }),
          );
        }

        throw new Error(`Unexpected request in SearchPage test: ${url}`);
      }),
    );

    const { container, cleanup } = await renderSearch('/search?q=a%20laptop');

    expect(container.textContent).toContain('No AI provider is configured');
    expect(container.textContent).toContain('Interpreted deterministically');
    expect(container.textContent).not.toContain('AI model interpreted the sentence');

    await cleanup();
  });
});
