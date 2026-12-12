import { act, type ComponentProps } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../lib/api/errors';
import type { CategoryFilterMetadata } from '../../lib/api/techwise';
import { DynamicCategoryFilters } from './DynamicCategoryFilters';

(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

const facetedMetadata: CategoryFilterMetadata = {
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
        { value: 'Intel Core i9', count: 2 },
        { value: 'AMD Ryzen 7', count: 2 },
        { value: 'AMD Ryzen 9', count: 1 },
        { value: 'Apple M3', count: 1 },
        { value: 'Apple M3 Pro', count: 1 },
        { value: 'Snapdragon X', count: 1 },
      ],
      facetType: 'MultiSelect',
    },
    {
      attributeCode: 'noise_cancelling',
      displayName: 'Noise cancelling',
      kind: 'boolean',
      dataType: 'boolean',
      unit: null,
      min: null,
      max: null,
      values: [
        { value: 'true', count: 2 },
        { value: 'false', count: 1 },
      ],
      facetType: 'Toggle',
    },
    {
      attributeCode: 'author',
      displayName: 'Author',
      kind: 'text',
      dataType: 'text',
      unit: null,
      min: null,
      max: null,
      values: [],
      facetType: 'MultiSelect',
    },
  ],
};

function emptyMetadata(): CategoryFilterMetadata {
  return {
    categoryCode: 'books',
    categoryName: 'Books',
    brands: [],
    minPrice: null,
    maxPrice: null,
    priceOptions: [],
    facets: [],
  };
}

async function renderFilters(overrides: Partial<ComponentProps<typeof DynamicCategoryFilters>> = {}) {
  const container = document.createElement('div');
  document.body.appendChild(container);
  const root: Root = createRoot(container);
  const props: ComponentProps<typeof DynamicCategoryFilters> = {
    categoryCode: 'laptops',
    metadata: facetedMetadata,
    isLoading: false,
    error: null,
    selectedBrands: [],
    onBrandToggle: vi.fn(),
    onBrandClear: vi.fn(),
    selectedMaxPrice: '',
    onMaxPriceChange: vi.fn(),
    selectedAttrs: [],
    onToggleValue: vi.fn(),
    onRangeChange: vi.fn(),
    onTextChange: vi.fn(),
    onReset: vi.fn(),
    activeCount: 0,
    ...overrides,
  };

  await act(async () => {
    root.render(<DynamicCategoryFilters {...props} />);
  });

  return {
    container,
    props,
    cleanup: async () => {
      await act(async () => {
        root.unmount();
      });
      container.remove();
    },
  };
}

function changeInput(input: HTMLInputElement | HTMLSelectElement, value: string) {
  const prototype = input instanceof HTMLSelectElement
    ? HTMLSelectElement.prototype
    : HTMLInputElement.prototype;
  const setter = Object.getOwnPropertyDescriptor(prototype, 'value')?.set;

  act(() => {
    setter?.call(input, value);
    input.dispatchEvent(new Event(
      input instanceof HTMLSelectElement ? 'change' : 'input',
      { bubbles: true },
    ));
  });
}

afterEach(() => {
  document.body.innerHTML = '';
});

describe('DynamicCategoryFilters schema rendering', () => {
  it('renders every declared facet type from the metadata payload', async () => {
    const { container, cleanup } = await renderFilters();

    expect(container.textContent).toContain('Brand');
    expect(container.textContent).toContain('Lenovo');
    expect(container.textContent).toContain('Maximum price');

    // Number facet: an explicit comparison operator plus one value, seeded from the URL.
    expect(container.textContent).toContain('RAM (GB)');
    const operator = container.querySelector<HTMLSelectElement>('select[aria-label="RAM operator"]');
    expect(operator?.value).toBe('min');
    const minInput = container.querySelector<HTMLInputElement>('input[aria-label="RAM minimum"]');
    expect(minInput?.placeholder).toBe('Value');

    // Enum facet: OR checkboxes with live counts.
    expect(container.textContent).toContain('Processor');
    expect(container.textContent).toContain('Intel Core i7');
    expect(container.textContent).toContain('(3)');

    // Boolean facet: explicit Yes/No rows.
    expect(container.textContent).toContain('Noise cancelling');
    expect(container.textContent).toContain('Yes');
    expect(container.textContent).toContain('No');

    // Text facet with no recorded values still renders a free-text control from the schema.
    const authorInput = container.querySelector<HTMLInputElement>('input[aria-label="Author contains"]');
    expect(authorInput).not.toBeNull();

    await cleanup();
  });

  it('filters long enum value lists with the facet search box', async () => {
    const { container, cleanup } = await renderFilters();

    const search = container.querySelector<HTMLInputElement>(
      'input[aria-label="Search Processor values"]',
    );
    expect(search).not.toBeNull();

    changeInput(search!, 'ryzen');

    expect(container.textContent).toContain('AMD Ryzen 7');
    expect(container.textContent).toContain('AMD Ryzen 9');
    expect(container.textContent).not.toContain('Apple M3 Pro');

    await cleanup();
  });

  it('emits typed callbacks and reflects the selected chips', async () => {
    const onRangeChange = vi.fn();
    const onToggleValue = vi.fn();
    const onBrandToggle = vi.fn();
    const { container, cleanup } = await renderFilters({
      selectedAttrs: ['ram_gb:min:32', 'processor:eq:Intel Core i7'],
      selectedBrands: ['HP'],
      activeCount: 3,
      onRangeChange,
      onToggleValue,
      onBrandToggle,
    });

    const valueInput = container.querySelector<HTMLInputElement>('input[aria-label="RAM minimum"]');
    changeInput(valueInput!, '48');
    expect(onRangeChange).toHaveBeenCalledWith('ram_gb', 'min', '48', { clearMax: false });

    const maxInput = container.querySelector<HTMLInputElement>('input[aria-label="RAM maximum"]');
    changeInput(maxInput!, '64');
    expect(onRangeChange).toHaveBeenCalledWith('ram_gb', 'max', '64');

    // Switching the operator rewrites the value the shopper last typed (`RAM > 48`), even if the
    // parent has not re-rendered with the new URL token yet.
    const operator = container.querySelector<HTMLSelectElement>('select[aria-label="RAM operator"]');
    changeInput(operator!, 'gt');
    expect(onRangeChange).toHaveBeenCalledWith('ram_gb', 'gt', '48', { clearMax: false });

    const ryzen = Array.from(container.querySelectorAll<HTMLInputElement>('input[type="checkbox"]'))
      .find((input) => input.closest('label')?.textContent?.includes('AMD Ryzen 7'));
    act(() => ryzen!.click());
    expect(onToggleValue).toHaveBeenCalledWith('processor', 'AMD Ryzen 7');

    const hp = Array.from(container.querySelectorAll<HTMLInputElement>('input[type="checkbox"]'))
      .find((input) => input.closest('label')?.textContent?.includes('HP'));
    act(() => hp!.click());
    expect(onBrandToggle).toHaveBeenCalledWith('HP');

    // The active-filter control stays visible and is labelled with the active count.
    const clear = Array.from(container.querySelectorAll('button'))
      .find((button) => button.textContent?.startsWith('Clear filters'));
    expect(clear?.textContent).toContain('(3)');

    await cleanup();
  });

  it('shows a tested empty state for a category without declared filters', async () => {
    const { container, cleanup } = await renderFilters({
      categoryCode: 'books',
      metadata: emptyMetadata(),
    });

    expect(container.textContent).toContain('No filters are declared for this category yet');
    expect(container.textContent).not.toContain('Brand');

    await cleanup();
  });

  it('renders loading and retryable error states', async () => {
    const loading = await renderFilters({ metadata: null, isLoading: true });
    expect(loading.container.textContent).toContain('Loading filters…');
    await loading.cleanup();

    const onRetry = vi.fn();
    const error = new ApiError({
      kind: 'http',
      status: 500,
      message: 'Filters are temporarily unavailable.',
      detail: 'Filters are temporarily unavailable.',
    });
    const failed = await renderFilters({ metadata: null, error, onRetry });

    expect(failed.container.textContent).toContain('Filters are temporarily unavailable.');
    const retry = Array.from(failed.container.querySelectorAll('button'))
      .find((button) => button.textContent === 'Retry filters');
    act(() => retry!.click());
    expect(onRetry).toHaveBeenCalledTimes(1);

    await failed.cleanup();
  });
});
