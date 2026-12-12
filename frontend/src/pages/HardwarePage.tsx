import { useEffect, useRef } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  Button,
  Container,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
} from '../components/ui';
import { Icon, type IconName } from '../components/ui/Icon';
import { ProductCard } from '../features/shop/ProductCard';
import { DynamicCategoryFilters } from '../features/shop/DynamicCategoryFilters';
import styles from '../features/shop/shop.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import {
  getCategories,
  getFilterMetadata,
  getProducts,
  getUserPreferences,
  type FacetDefinition,
} from '../lib/api/techwise';

const pageSize = 12;

const categoryIcons: Record<string, IconName> = {
  laptops: 'cpu',
  smartphones: 'activity',
  tablets: 'layers',
  monitors: 'columns',
  headphones: 'sparkles',
  washing_machines: 'refresh',
  clothing: 'package',
  furniture: 'home',
  beauty: 'shield-check',
  books: 'book',
  home_kitchen: 'home',
  sports_outdoor: 'activity',
};

/** Human label for one `code:op:value` filter token. */
function describeAttr(attr: string, facets: FacetDefinition[]): string {
  const [code, operation, ...valueParts] = attr.split(':');
  const value = valueParts.join(':');
  const facet = facets.find((item) => item.attributeCode === code);
  const label = facet?.displayName ?? code.replace(/_/g, ' ');

  if (operation === 'min') {
    return `${label}: ≥ ${value}${facet?.unit ? ` ${facet.unit}` : ''}`;
  }

  if (operation === 'max') {
    return `${label}: ≤ ${value}${facet?.unit ? ` ${facet.unit}` : ''}`;
  }

  if (operation === 'gt') {
    return `${label}: > ${value}${facet?.unit ? ` ${facet.unit}` : ''}`;
  }

  if (operation === 'gte') {
    return `${label}: ≥ ${value}${facet?.unit ? ` ${facet.unit}` : ''}`;
  }

  if (operation === 'lt') {
    return `${label}: < ${value}${facet?.unit ? ` ${facet.unit}` : ''}`;
  }

  if (operation === 'lte') {
    return `${label}: ≤ ${value}${facet?.unit ? ` ${facet.unit}` : ''}`;
  }

  if (operation === 'eq') {
    return `${label}: = ${value}${facet?.unit ? ` ${facet.unit}` : ''}`;
  }

  if (operation === 'contains') {
    return `${label}: contains “${value}”`;
  }

  return `${label}: ${value}`;
}

export function HardwarePage() {
  useDocumentTitle('Shop products');
  const [params, setParams] = useSearchParams();
  const category = params.get('category') ?? '';
  const maxPrice = params.get('maxPrice') ?? '';
  const sort = params.get('sort') ?? 'relevance';
  const page = Number(params.get('page') ?? '1') || 1;
  const attrs = params.getAll('attr');
  const brands = params.getAll('brand');
  const currency = (params.get('currency') ?? '').toUpperCase();
  const { session } = useSession();
  const sessionKey = session?.user.userId ?? '';
  const preferences = useApiResource((signal) => getUserPreferences(signal), {
    enabled: Boolean(session),
    key: sessionKey,
  });
  const appliedPreferences = useRef<string | null>(null);

  /**
   * Apply the account's default category, saved filter preset and preferred currency once, and only
   * when the shopper arrived at /hardware without any explicit query. A deep link or an existing
   * filter always wins; the stored preference never overrides a deliberate choice.
   */
  useEffect(() => {
    const stored = preferences.data;

    if (!stored) {
      return;
    }

    const appliedKey = `${sessionKey}:${stored.updatedAt}`;

    if (appliedPreferences.current === appliedKey) {
      return;
    }

    appliedPreferences.current = appliedKey;

    if (params.toString().length > 0) {
      return;
    }

    const next = new URLSearchParams();
    const categoryCode = stored.defaultCategoryCode;

    if (categoryCode) {
      next.set('category', categoryCode);
    }

    const preset = categoryCode
      ? stored.filterPresets.find((item) => item.categoryCode === categoryCode)
      : undefined;

    if (preset) {
      // Only catalogue filter keys are copied; a stored preset cannot inject an unknown page or
      // sort parameter into the URL.
      const parsed = new URLSearchParams(preset.query);

      ['brand', 'attr', 'maxPrice', 'currency', 'sort'].forEach((key) => {
        parsed.getAll(key).forEach((value) => next.append(key, value));
      });
    }

    if (stored.preferredCurrencyCode && !next.has('currency')) {
      next.set('currency', stored.preferredCurrencyCode);
    }

    if (next.toString().length > 0) {
      setParams(next, { replace: true });
    }
  }, [preferences.data, params, sessionKey, setParams]);

  const categories = useApiResource((signal) => getCategories(signal));
  const filterMetadata = useApiResource(
    (signal) => getFilterMetadata(category, { brand: brands, maxPrice, attrs, currency }, signal),
    { key: `filter-meta-${category}|${brands.join(',')}|${maxPrice}|${attrs.join(',')}|${currency}` },
  );
  const products = useApiResource(
    (signal) =>
      getProducts(
        {
          page,
          pageSize,
          sort,
          category: category || undefined,
          brand: brands,
          maxPrice: maxPrice || undefined,
          attrs: attrs.length > 0 ? attrs : undefined,
          currency: currency || undefined,
        },
        signal,
      ),
    {
      key: `${category}|${brands.join(',')}|${maxPrice}|${sort}|${page}|${attrs.join(',')}|${currency}`,
    },
  );

  const replaceParams = (next: URLSearchParams) => {
    setParams(next, { replace: true });
  };

  const update = (key: string, value: string) => {
    const next = new URLSearchParams(params);

    if (value) {
      next.set(key, value);
    } else {
      next.delete(key);
    }

    if (key !== 'page') {
      next.delete('page');
    }

    replaceParams(next);
  };

  const selectCategory = (nextCategory: string) => {
    const next = new URLSearchParams();

    if (nextCategory) {
      next.set('category', nextCategory);
    }

    if (sort !== 'relevance') {
      next.set('sort', sort);
    }

    replaceParams(next);
  };

  const writeAttrs = (nextAttrs: string[]) => {
    const next = new URLSearchParams(params);

    next.delete('attr');
    nextAttrs.forEach((attr) => next.append('attr', attr));
    next.delete('page');
    replaceParams(next);
  };

  const toggleBrand = (brand: string) => {
    const next = new URLSearchParams(params);
    const current = next.getAll('brand');
    const nextBrands = current.includes(brand)
      ? current.filter((item) => item !== brand)
      : [...current, brand];

    next.delete('brand');
    nextBrands.forEach((item) => next.append('brand', item));
    next.delete('page');
    replaceParams(next);
  };

  const toggleAttrValue = (code: string, value: string) => {
    const token = `${code}:eq:${value}`;
    const current = attrs.filter((item) => item.startsWith(`${code}:eq:`));
    const withoutCode = attrs.filter((item) => !item.startsWith(`${code}:`));
    const nextValues = current.includes(token)
      ? current.filter((item) => item !== token)
      : [...current, token];

    writeAttrs([...withoutCode, ...nextValues]);
  };

  const setRange = (
    code: string,
    bound: 'min' | 'max' | 'gt' | 'gte' | 'lt' | 'lte' | 'eq',
    value: string,
    options?: { clearMax?: boolean },
  ) => {
    if (bound === 'max') {
      const withoutBound = attrs.filter((item) => !item.startsWith(`${code}:max:`));
      writeAttrs(value ? [...withoutBound, `${code}:max:${value}`] : withoutBound);
      return;
    }

    // The comparison side of a numeric facet is a single operator. Replacing it removes whatever
    // previous operator token existed, so `RAM > 8` can never sit beside a stale `RAM ≥ 8`.
    const comparisonOperators = ['min', 'gt', 'gte', 'lt', 'lte', 'eq'];
    const withoutComparison = attrs.filter(
      (item) => !comparisonOperators.some((operator) => item.startsWith(`${code}:${operator}:`)),
    );
    // `<`, `≤` and `=` already state the upper bound; choosing one also drops a legacy max token
    // in the same write so the URL never carries two contradictory upper bounds.
    const base = options?.clearMax
      ? withoutComparison.filter((item) => !item.startsWith(`${code}:max:`))
      : withoutComparison;

    writeAttrs(value ? [...base, `${code}:${bound}:${value}`] : base);
  };

  const setText = (code: string, value: string) => {
    const withoutText = attrs.filter((item) => !item.startsWith(`${code}:contains:`));
    writeAttrs(value ? [...withoutText, `${code}:contains:${value}`] : withoutText);
  };

  const removeAttrToken = (token: string) => {
    writeAttrs(attrs.filter((item) => item !== token));
  };

  const reset = () => {
    const next = new URLSearchParams();

    if (category) {
      next.set('category', category);
    }

    if (sort !== 'relevance') {
      next.set('sort', sort);
    }

    replaceParams(next);
  };

  const facets = filterMetadata.data?.facets ?? [];
  const totalPages = products.data
    ? Math.max(1, Math.ceil(products.data.total / products.data.pageSize))
    : 1;
  const selectedCategory = categories.data?.find((item) => item.categoryCode === category);
  const visibleCategories = (categories.data ?? []).filter(
    (item) => item.productCount > 0 || item.categoryCode === category,
  );
  const activeCount = attrs.length + brands.length + (maxPrice ? 1 : 0) + (currency ? 1 : 0);
  const hasActiveFilters = activeCount > 0;

  return (
    <>
      <PageHeader
        eyebrow="Shop"
        title={selectedCategory ? selectedCategory.name : 'All products'}
        lede="Every card is served by the product API. Filters are built from each category's declared attributes, so the controls change with the category you are browsing."
      />

      <Container>
        <div className={styles.filterRow} role="group" aria-label="Categories">
          <button
            type="button"
            className={`${styles.chipToggle} ${category === '' ? styles.chipActive : ''}`}
            onClick={() => selectCategory('')}
          >
            <Icon name="box" size={12} /> All products
          </button>
          {visibleCategories.map((item) => (
            <button
              key={item.categoryCode}
              type="button"
              className={`${styles.chipToggle} ${category === item.categoryCode ? styles.chipActive : ''}`}
              onClick={() => selectCategory(item.categoryCode)}
            >
              <Icon name={categoryIcons[item.categoryCode] ?? 'box'} size={12} /> {item.name}
              <span className={styles.chipCount}> {item.productCount}</span>
            </button>
          ))}
        </div>

        <div className={styles.shopLayout}>
          <DynamicCategoryFilters
            categoryCode={category}
            metadata={filterMetadata.data}
            isLoading={filterMetadata.isLoading}
            error={filterMetadata.error}
            onRetry={() => void filterMetadata.reload()}
            selectedBrands={brands}
            onBrandToggle={toggleBrand}
            onBrandClear={() => {
              const next = new URLSearchParams(params);
              next.delete('brand');
              next.delete('page');
              replaceParams(next);
            }}
            selectedMaxPrice={maxPrice}
            onMaxPriceChange={(value) => update('maxPrice', value)}
            selectedAttrs={attrs}
            onToggleValue={toggleAttrValue}
            onRangeChange={setRange}
            onTextChange={setText}
            onReset={reset}
            activeCount={activeCount}
          />

          <div>
            <div className={styles.resultsHead}>
              <span className={styles.hintText}>
                {products.data
                  ? `${products.data.total} product${products.data.total === 1 ? '' : 's'}`
                  : 'Loading products…'}
                {hasActiveFilters
                  ? ` · ${activeCount} filter${activeCount === 1 ? '' : 's'} active`
                  : ''}
              </span>

              <label className={styles.sortRow}>
                <Icon name="sliders" size={13} /> Sort
                <select
                  value={sort}
                  onChange={(event) => update('sort', event.target.value)}
                  aria-label="Sort products"
                >
                  <option value="relevance">Recommended</option>
                  <option value="price">Price: low to high</option>
                  <option value="price_desc">Price: high to low</option>
                  <option value="rating">Rating</option>
                  <option value="name">Name</option>
                </select>
              </label>
            </div>

            {hasActiveFilters ? (
              <div className={styles.activeFilters} aria-label="Active filters">
                {brands.map((brand) => (
                  <button
                    key={`brand-${brand}`}
                    type="button"
                    className={`${styles.chipToggle} ${styles.chipActive}`}
                    onClick={() => toggleBrand(brand)}
                  >
                    Brand: {brand}
                    <Icon name="x" size={11} />
                  </button>
                ))}

                {maxPrice ? (
                  <button
                    type="button"
                    className={`${styles.chipToggle} ${styles.chipActive}`}
                    onClick={() => update('maxPrice', '')}
                  >
                    Up to {currency || filterMetadata.data?.currencyCode || 'EGP'}{' '}
                    {Number(maxPrice).toLocaleString()}
                    <Icon name="x" size={11} />
                  </button>
                ) : null}

                {currency ? (
                  <button
                    type="button"
                    className={`${styles.chipToggle} ${styles.chipActive}`}
                    onClick={() => update('currency', '')}
                    title="Prices are never converted; this filters to products recorded in this currency."
                  >
                    Currency: {currency}
                    <Icon name="x" size={11} />
                  </button>
                ) : null}

                {attrs.map((attr) => (
                  <button
                    key={attr}
                    type="button"
                    className={`${styles.chipToggle} ${styles.chipActive}`}
                    onClick={() => removeAttrToken(attr)}
                  >
                    {describeAttr(attr, facets)}
                    <Icon name="x" size={11} />
                  </button>
                ))}
              </div>
            ) : null}

            {products.isLoading ? <LoadingState label="Loading products…" /> : null}
            {products.error ? (
              <ErrorState error={products.error} onRetry={() => void products.reload()} />
            ) : null}

            {products.data && products.data.items.length === 0 ? (
              <EmptyState
                icon="filter"
                title={
                  selectedCategory && selectedCategory.productCount === 0
                    ? 'No products yet for this category'
                    : 'No product matches these filters'
                }
                description={
                  selectedCategory && selectedCategory.productCount === 0
                    ? 'No products have been imported for this category yet. The catalogue only lists sourced products, so it stays empty rather than being filled with placeholders.'
                    : 'Widen the price ceiling, clear an attribute filter, or pick another category.'
                }
                action={
                  <Button size="sm" variant="secondary" onClick={reset}>
                    Clear filters
                  </Button>
                }
              />
            ) : null}

            {products.data && products.data.items.length > 0 ? (
              <>
                <div className={styles.productGrid}>
                  {products.data.items.map((item) => (
                    <ProductCard key={item.product.productId} item={item} />
                  ))}
                </div>

                {totalPages > 1 ? (
                  <div className={styles.pager}>
                    <Button
                      variant="secondary"
                      size="sm"
                      disabled={page <= 1}
                      onClick={() => update('page', String(page - 1))}
                    >
                      Previous
                    </Button>
                    <span>
                      Page {products.data.page} of {totalPages}
                    </span>
                    <Button
                      variant="secondary"
                      size="sm"
                      disabled={page >= totalPages}
                      onClick={() => update('page', String(page + 1))}
                    >
                      Next
                    </Button>
                  </div>
                ) : null}
              </>
            ) : null}
          </div>
        </div>
      </Container>
    </>
  );
}
