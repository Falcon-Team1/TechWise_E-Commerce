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
import { getCategories, getFilterMetadata, getProducts, type FacetDefinition } from '../lib/api/techwise';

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
};

function facetLabel(facet: FacetDefinition): string {
  const niche = facet.attributeCode.replace(/_/g, ' ');
  return niche.charAt(0).toUpperCase() + niche.slice(1);
}

export function HardwarePage() {
  useDocumentTitle('Shop products');
  const [params, setParams] = useSearchParams();
  const category = params.get('category') ?? '';
  const brand = params.get('brand') ?? '';
  const maxPrice = params.get('maxPrice') ?? '';
  const sort = params.get('sort') ?? 'relevance';
  const page = Number(params.get('page') ?? '1') || 1;
  const attrs = params.getAll('attr');

  const categories = useApiResource((signal) => getCategories(signal));
  const filterMetadata = useApiResource(
    (signal) => getFilterMetadata(category, signal),
    { key: `filter-meta-${category}` },
  );
  const products = useApiResource(
    (signal) =>
      getProducts(
        {
          page,
          pageSize,
          sort,
          category: category || undefined,
          brand: brand || undefined,
          maxPrice: maxPrice || undefined,
          attrs: attrs.length > 0 ? attrs : undefined,
        },
        signal,
      ),
    { key: `${category}|${brand}|${maxPrice}|${sort}|${page}|${attrs.join(',')}` },
  );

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

    setParams(next, { replace: true });
  };

  const setAttr = (code: string, value: string) => {
    const next = new URLSearchParams(params);
    const existing = next.getAll('attr').filter((item) => !item.startsWith(`${code}:`));

    next.delete('attr');
    existing.forEach((item) => next.append('attr', item));

    if (value) {
      next.append('attr', `${code}:${value}`);
    }

    next.delete('page');
    setParams(next, { replace: true });
  };

  const reset = () => {
    setParams({}, { replace: true });
  };

  const totalPages = products.data ? Math.max(1, Math.ceil(products.data.total / products.data.pageSize)) : 1;
  const selectedCategory = categories.data?.find((item) => item.categoryCode === category);
  const visibleCategories = (categories.data ?? []).filter(
    (item) => item.productCount > 0 || item.categoryCode === category,
  );
  const activeCount = attrs.length + (brand ? 1 : 0) + (maxPrice ? 1 : 0);

  return (
    <>
      <PageHeader
        eyebrow="Shop"
        title={selectedCategory ? selectedCategory.name : 'All products'}
        lede="Every card is served by the product API. Filters are derived from the facts recorded for the category you are browsing."
      />

      <Container>
        <div className={styles.filterRow} role="group" aria-label="Categories">
          <button
            type="button"
            className={`${styles.chipToggle} ${category === '' ? styles.chipActive : ''}`}
            onClick={() => update('category', '')}
          >
            <Icon name="box" size={12} /> All products
          </button>
          {visibleCategories.map((item) => (
            <button
              key={item.categoryCode}
              type="button"
              className={`${styles.chipToggle} ${category === item.categoryCode ? styles.chipActive : ''}`}
              onClick={() => update('category', item.categoryCode)}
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
            selectedBrand={brand}
            onBrandChange={(val) => update('brand', val)}
            selectedMaxPrice={maxPrice}
            onMaxPriceChange={(val) => update('maxPrice', val)}
            selectedAttrs={attrs}
            onAttrChange={(code, val) => setAttr(code, val)}
            onReset={reset}
            activeCount={activeCount}
          />

          <div>
            <div className={styles.resultsHead}>
              <span className={styles.hintText}>
                {products.data ? `${products.data.total} product${products.data.total === 1 ? '' : 's'}` : 'Loading products…'}
                {activeCount > 0 ? ` · ${activeCount} filter${activeCount === 1 ? '' : 's'} active` : ''}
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

            {attrs.length > 0 ? (
              <div className={styles.activeFilters}>
                {attrs.map((attr) => {
                  const [code, rest] = attr.split(':', 2);
                  const facet = filterMetadata.data?.facets.find((item) => item.attributeCode === code);
                  return (
                    <button
                      key={attr}
                      type="button"
                      className={`${styles.chipToggle} ${styles.chipActive}`}
                      onClick={() => setAttr(code, '')}
                    >
                      {facet?.displayName ?? facetLabel({ attributeCode: code } as FacetDefinition)}: {rest?.replace('gte:', '≥ ').replace('eq:', '')}
                      <Icon name="x" size={11} />
                    </button>
                  );
                })}
              </div>
            ) : null}

            {products.isLoading ? <LoadingState label="Loading products…" /> : null}
            {products.error ? <ErrorState error={products.error} onRetry={() => void products.reload()} /> : null}

            {products.data && products.data.items.length === 0 ? (
              <EmptyState
                icon="filter"
                title="No product matches these filters"
                description={
                  selectedCategory && selectedCategory.productCount === 0
                    ? 'No products have been imported for this category yet. The catalogue only lists sourced products, so it stays empty rather than being filled with placeholders.'
                    : 'Widen the price ceiling, clear an attribute filter, or pick another category.'
                }
                action={<Button size="sm" variant="secondary" onClick={reset}>Clear filters</Button>}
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
                    <span>Page {products.data.page} of {totalPages}</span>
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
//Shahd//