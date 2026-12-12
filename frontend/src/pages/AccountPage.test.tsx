import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { clearSession, saveSession } from '../lib/auth/session';
import { AccountPage } from './AccountPage';

// React 19's act() needs the test environment flag when there is no test renderer.
(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

function jsonResponse(body: unknown, status = 200) {
  return new Response(body === null ? null : JSON.stringify(body), {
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

function signIn() {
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
}

function changeInput(input: HTMLInputElement, value: string) {
  const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set;
  act(() => {
    setter?.call(input, value);
    input.dispatchEvent(new Event('input', { bubbles: true }));
  });
}

const categories = [
  {
    categoryCode: 'laptops',
    name: 'Laptops',
    productCount: 5,
    capabilities: { supportsCompatibility: true },
  },
];

const preferences = {
  defaultCategoryCode: 'laptops',
  preferredCurrencyCode: 'EGP',
  filterPresets: [{ categoryCode: 'laptops', query: 'brand=Falcon&attr=ram_gb:min:16' }],
  onboardingCompleted: false,
  theme: 'light',
  emailNotificationsEnabled: false,
  locale: null,
  updatedAt: '2026-12-09T00:00:00.000Z',
};

const savedComparison = {
  savedComparisonId: '22222222-2222-2222-2222-222222222222',
  name: 'Falcon vs Nexus',
  createdAt: '2026-12-09T01:00:00.000Z',
  products: [
    { productId: 'p-1', name: 'Falcon Strike 15', brand: 'Falcon', categoryCode: 'laptops' },
    { productId: 'p-2', name: 'Nexus Pro 16', brand: 'Nexus', categoryCode: 'laptops' },
  ],
};

const decisionSummary = {
  decisionRequestId: '33333333-3333-3333-3333-333333333333',
  createdAt: '2026-12-09T02:00:00.000Z',
  intentText: 'Light laptop for travel',
  budgetMaximum: 40000,
  currencyCode: 'EGP',
  candidateCount: 2,
  recommendedProductName: 'Falcon Air 14',
  topScore: 0.812,
};

const decisionDetail = {
  decisionRequestId: decisionSummary.decisionRequestId,
  createdAt: decisionSummary.createdAt,
  intentText: decisionSummary.intentText,
  budgetMaximum: decisionSummary.budgetMaximum,
  currencyCode: 'EGP',
  ruleCode: 'techwise.default',
  ruleVersionLabel: 'v1',
  summary: 'Falcon Air 14 wins on portability and price.',
  candidates: [
    {
      productId: 'p-1',
      name: 'Falcon Air 14',
      brand: 'Falcon',
      categoryCode: 'laptops',
      productAssetIds: [],
    },
  ],
  ranking: [
    {
      productId: 'p-1',
      name: 'Falcon Air 14',
      rank: 1,
      score: 0.812,
      breakdown: [
        {
          criterionCode: 'price_fit',
          displayName: 'Price fit',
          rawValue: 28000,
          normalisedScore: 0.8,
          weight: 0.5,
          contribution: 0.4,
          note: 'Within budget',
        },
      ],
    },
  ],
};

interface Call {
  url: string;
  method: string;
  body: unknown;
}

async function renderAccount(stub: (call: Call) => Response | null) {
  signIn();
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

      const response = stub(call);

      if (!response) {
        throw new Error(`Unexpected request in AccountPage test: ${call.method} ${call.url}`);
      }

      return response;
    }),
  );

  const container = document.createElement('div');
  document.body.appendChild(container);
  const root: Root = createRoot(container);

  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={['/account']}>
        <AccountPage />
      </MemoryRouter>,
    );
  });
  await flush();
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

function baseStub(extra: (call: Call) => Response | null = () => null) {
  return (call: Call): Response | null => {
    const extraResponse = extra(call);

    if (extraResponse) {
      return extraResponse;
    }

    if (call.url.startsWith('/api/v1/catalog/categories')) {
      return jsonResponse(categories);
    }

    if (call.url.startsWith('/api/v1/me/preferences')) {
      return jsonResponse(preferences);
    }

    if (call.url.startsWith('/api/v1/comparisons/saved')) {
      return jsonResponse([]);
    }

    if (call.url.startsWith('/api/v1/decisions/history')) {
      return jsonResponse([]);
    }

    return null;
  };
}

afterEach(() => {
  vi.unstubAllGlobals();
  clearSession();
  document.body.innerHTML = '';
});

describe('AccountPage saved comparisons', () => {
  it('lists a saved comparison, renames it and deletes it through the backend', async () => {
    let deleted = false;

    const { container, calls, cleanup } = await renderAccount((call) => {
      if (call.url === '/api/v1/comparisons/saved' && call.method === 'GET') {
        return jsonResponse(deleted ? [] : [savedComparison]);
      }

      if (call.url === `/api/v1/comparisons/saved/${savedComparison.savedComparisonId}` && call.method === 'PATCH') {
        return jsonResponse({ ...savedComparison, name: (call.body as { name: string }).name });
      }

      if (call.url === `/api/v1/comparisons/saved/${savedComparison.savedComparisonId}` && call.method === 'DELETE') {
        deleted = true;
        return new Response(null, { status: 204 });
      }

      return baseStub()(call);
    });

    expect(container.textContent).toContain('Falcon vs Nexus');
    expect(container.textContent).toContain('Falcon Strike 15');

    const rename = container.querySelector<HTMLInputElement>('input[aria-label="Rename Falcon vs Nexus"]');
    expect(rename).not.toBeNull();

    changeInput(rename!, 'Travel shortlist');

    const saveName = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Save name'),
    );
    expect(saveName).not.toBeNull();

    await act(async () => {
      saveName!.click();
    });
    await flush();
    await flush();

    expect(calls.some((call) => call.method === 'PATCH')).toBe(true);
    expect(calls.find((call) => call.method === 'PATCH')?.body).toEqual({ name: 'Travel shortlist' });
    expect(container.textContent).toContain('Renamed to “Travel shortlist”.');

    const deleteButton = Array.from(container.querySelectorAll('button')).find(
      (button) => button.textContent?.trim() === 'Delete',
    );
    expect(deleteButton).not.toBeNull();

    await act(async () => {
      deleteButton!.click();
    });

    expect(document.body.textContent).toContain('Delete this saved comparison?');

    const confirm = Array.from(document.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Delete comparison'),
    );
    expect(confirm).not.toBeNull();

    await act(async () => {
      confirm!.click();
    });
    await flush();
    await flush();

    expect(calls.some((call) => call.method === 'DELETE')).toBe(true);
    expect(container.textContent).toContain('Deleted “Falcon vs Nexus”.');
    expect(container.textContent).toContain('No saved comparisons yet');

    await cleanup();
  });
});

describe('AccountPage preferences', () => {
  it('loads the stored defaults and saves a partial update', async () => {
    const { container, calls, cleanup } = await renderAccount((call) => {
      if (call.url === '/api/v1/me/preferences' && call.method === 'PATCH') {
        return jsonResponse({ ...preferences, onboardingCompleted: true });
      }

      return baseStub()(call);
    });

    const defaultCategory = Array.from(container.querySelectorAll('select')).find((select) =>
      select.closest('div')?.textContent?.includes('Default category'),
    );

    expect(defaultCategory?.value).toBe('laptops');
    expect(container.textContent).toContain('EGP');

    // Onboarding is retired: the account surface no longer exposes an onboarding completion toggle.
    expect(container.textContent).not.toContain('Onboarding completed');

    const save = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Save preferences'),
    );
    expect(save).not.toBeNull();

    await act(async () => {
      save!.click();
    });
    await flush();
    await flush();

    const patch = calls.find((call) => call.method === 'PATCH');
    expect(patch).toBeDefined();
    expect(patch!.body).toMatchObject({
      defaultCategoryCode: 'laptops',
      preferredCurrencyCode: 'EGP',
      filterPresets: [{ categoryCode: 'laptops', query: 'brand=Falcon&attr=ram_gb:min:16' }],
    });
    expect(patch!.body).not.toHaveProperty('onboardingCompleted');

    expect(container.textContent).toContain('Preferences saved.');

    await cleanup();
  });
});

describe('AccountPage decision history', () => {
  it('opens a stored decision session and shows its ranking and breakdown', async () => {
    const { container, cleanup } = await renderAccount(
      baseStub((call) => {
        if (call.url === '/api/v1/decisions/history') {
          return jsonResponse([decisionSummary]);
        }

        if (call.url === `/api/v1/decisions/history/${decisionSummary.decisionRequestId}`) {
          return jsonResponse(decisionDetail);
        }

        return null;
      }),
    );

    expect(container.textContent).toContain('Light laptop for travel');
    expect(container.textContent).toContain('Falcon Air 14');

    const open = Array.from(container.querySelectorAll('button')).find(
      (button) => button.textContent?.trim() === 'Open',
    );
    expect(open).not.toBeNull();

    await act(async () => {
      open!.click();
    });
    await flush();
    await flush();

    expect(container.textContent).toContain('Rule techwise.default');
    expect(container.textContent).toContain('Falcon Air 14 wins on portability and price.');
    expect(container.textContent).toContain('Price fit: 0.400');
    expect(container.textContent).toContain('Within budget');

    await cleanup();
  });
});
