import { useEffect, useMemo, useRef, useState } from 'react';
import { Button } from '../../components/ui';
import { Icon } from '../../components/ui/Icon';
import type { ApiError } from '../../lib/api/errors';
import { formatMoney, type CategoryFilterMetadata, type FacetDefinition } from '../../lib/api/techwise';
import styles from './shop.module.css';

export interface DynamicCategoryFiltersProps {
  categoryCode: string;
  metadata?: CategoryFilterMetadata | null;
  isLoading?: boolean;
  error?: ApiError | null;
  onRetry?: () => void;
  selectedBrands: string[];
  onBrandToggle: (brand: string) => void;
  onBrandClear: () => void;
  selectedMaxPrice: string;
  onMaxPriceChange: (maxPrice: string) => void;
  selectedAttrs: string[];
  onToggleValue: (code: string, value: string) => void;
  onRangeChange: (
    code: string,
    bound: 'min' | 'max' | 'gt' | 'gte' | 'lt' | 'lte' | 'eq',
    value: string,
    options?: { clearMax?: boolean },
  ) => void;
  onTextChange: (code: string, value: string) => void;
  onReset: () => void;
  activeCount: number;
}

function formatPrice(amount: number, currencyCode?: string | null): string {
  return formatMoney(amount, currencyCode ?? '');
}

function attrValue(
  attrs: string[],
  code: string,
  bound: 'min' | 'max' | 'contains' | 'gt' | 'gte' | 'lt' | 'lte' | 'eq',
): string {
  const prefix = `${code}:${bound}:`;
  const match = attrs.find((item) => item.startsWith(prefix));
  return match ? match.slice(prefix.length) : '';
}

function isSelected(attrs: string[], code: string, value: string): boolean {
  return attrs.includes(`${code}:eq:${value}`);
}

/** Free-text filter; commits on Enter or blur so every keystroke is not a request. */
function TextFacetInput({
  label,
  value,
  onCommit,
}: {
  label: string;
  value: string;
  onCommit: (value: string) => void;
}) {
  const commit = (input: HTMLInputElement) => {
    const next = input.value.trim();

    if (next !== value) {
      onCommit(next);
    }
  };

  return (
    <input
      key={value}
      type="search"
      className={styles.filterSelect}
      defaultValue={value}
      placeholder={`Search ${label.toLowerCase()}`}
      aria-label={`${label} contains`}
      onBlur={(event) => commit(event.currentTarget)}
      onKeyDown={(event) => {
        if (event.key === 'Enter') {
          event.preventDefault();
          commit(event.currentTarget);
        }
      }}
    />
  );
}

function MultiSelectFacet({
  facet,
  selectedAttrs,
  onToggleValue,
  onTextChange,
}: {
  facet: FacetDefinition;
  selectedAttrs: string[];
  onToggleValue: (code: string, value: string) => void;
  onTextChange: (code: string, value: string) => void;
}) {
  const [search, setSearch] = useState('');

  const filtered = useMemo(() => {
    const query = search.trim().toLowerCase();
    return query
      ? facet.values.filter((item) => item.value.toLowerCase().includes(query))
      : facet.values;
  }, [facet.values, search]);

  // A text attribute with no recorded values yet (an empty category) renders as a free-text box
  // from its schema instead of disappearing.
  if (facet.values.length === 0) {
    return (
      <TextFacetInput
        label={facet.displayName}
        value={attrValue(selectedAttrs, facet.attributeCode, 'contains')}
        onCommit={(value) => onTextChange(facet.attributeCode, value)}
      />
    );
  }

  return (
    <>
      {facet.values.length > 6 ? (
        <input
          type="search"
          className={styles.filterSelect}
          value={search}
          placeholder={`Find ${facet.displayName.toLowerCase()}`}
          aria-label={`Search ${facet.displayName} values`}
          onChange={(event) => setSearch(event.target.value)}
        />
      ) : null}

      <div className={styles.facetOptions} role="group" aria-label={facet.displayName}>
        {filtered.map((item) => (
          <label key={item.value} className={styles.facetCheckbox}>
            <input
              type="checkbox"
              checked={isSelected(selectedAttrs, facet.attributeCode, item.value)}
              onChange={() => onToggleValue(facet.attributeCode, item.value)}
            />
            <span>
              {item.value}
              <span className={styles.chipCount}> ({item.count})</span>
            </span>
          </label>
        ))}
      </div>

      {filtered.length === 0 ? (
        <p className={styles.facetHint}>No value matches “{search}”.</p>
      ) : null}
    </>
  );
}

function RangeFacet({
  facet,
  selectedAttrs,
  onRangeChange,
}: {
  facet: FacetDefinition;
  selectedAttrs: string[];
  onRangeChange: (
    code: string,
    bound: 'min' | 'max' | 'gt' | 'gte' | 'lt' | 'lte' | 'eq',
    value: string,
    options?: { clearMax?: boolean },
  ) => void;
}) {
  const comparisonOperators = ['min', 'gt', 'gte', 'lt', 'lte', 'eq'] as const;
  const selectedOp = comparisonOperators.find((operator) =>
    selectedAttrs.some((item) => item.startsWith(`${facet.attributeCode}:${operator}:`)),
  );
  const [operator, setOperator] = useState<(typeof comparisonOperators)[number]>(
    selectedOp ?? 'min',
  );
  // The typed value is kept locally so it survives the URL round-trip. Writing straight into the
  // router means a fast operator switch could otherwise run before the new params render and lose
  // the number the shopper just entered.
  const [minimum, setMinimum] = useState(() =>
    attrValue(selectedAttrs, facet.attributeCode, selectedOp ?? 'min'),
  );
  const [maximum, setMaximum] = useState(() =>
    attrValue(selectedAttrs, facet.attributeCode, 'max'),
  );
  const minimumRef = useRef<HTMLInputElement>(null);
  const maximumRef = useRef<HTMLInputElement>(null);
  const lastAttrs = useRef(selectedAttrs);
  const usesUpperBoundOperator = operator === 'lt' || operator === 'lte' || operator === 'eq';

  const [lastSelectedOp, setLastSelectedOp] = useState(selectedOp);
  // Browser Back/Forward can change the URL while this panel stays mounted, so the visible
  // operator follows the token that is actually filtering. Adjusting state during render is the
  // documented way to respond to a changed input without an extra effect pass.
  if (selectedOp !== lastSelectedOp) {
    setLastSelectedOp(selectedOp);
    if (selectedOp) {
      setOperator(selectedOp);
    }
  }

  // Adopt values written by chips, Back/Forward or a preset. Local state is only replaced when the
  // URL token list actually changed and the shopper is not editing that field.
  useEffect(() => {
    if (lastAttrs.current === selectedAttrs) {
      return;
    }

    lastAttrs.current = selectedAttrs;
    const urlOperator = selectedOp ?? 'min';
    if (document.activeElement !== minimumRef.current) {
      setMinimum(attrValue(selectedAttrs, facet.attributeCode, urlOperator));
    }
    if (document.activeElement !== maximumRef.current) {
      setMaximum(attrValue(selectedAttrs, facet.attributeCode, 'max'));
    }
  }, [facet.attributeCode, selectedAttrs, selectedOp]);

  // Switching the operator rewrites the same value, so the URL and API immediately carry the new
  // strict/inclusive meaning instead of leaving a stale token behind.
  const changeOperator = (next: (typeof comparisonOperators)[number]) => {
    setOperator(next);
    if (minimum !== '') {
      onRangeChange(facet.attributeCode, next, minimum, {
        clearMax: next === 'lt' || next === 'lte' || next === 'eq',
      });
    } else if (next === 'lt' || next === 'lte' || next === 'eq') {
      setMaximum('');
      onRangeChange(facet.attributeCode, 'max', '');
    }
  };

  return (
    <div className={styles.facetRange}>
      <label className={styles.facetRangeField}>
        <span className={styles.facetHint}>Compare</span>
        <select
          className={styles.filterSelect}
          value={operator}
          aria-label={`${facet.displayName} operator`}
          onChange={(event) =>
            changeOperator(event.target.value as (typeof comparisonOperators)[number])
          }
        >
          <option value="min">≥ at least (inclusive)</option>
          <option value="gt">&gt; strictly more than</option>
          <option value="lte">≤ at most (inclusive)</option>
          <option value="lt">&lt; strictly less than</option>
          <option value="eq">= exactly</option>
        </select>
      </label>
      <div className={styles.facetRangeBounds}>
        <label className={styles.facetRangeField}>
          <span className={styles.facetHint}>Value</span>
          <input
            ref={minimumRef}
            type="number"
            className={styles.filterSelect}
            value={minimum}
            inputMode="decimal"
            placeholder="Value"
            aria-label={`${facet.displayName} minimum`}
            onChange={(event) => {
              setMinimum(event.target.value);
              onRangeChange(facet.attributeCode, operator, event.target.value, {
                clearMax: usesUpperBoundOperator,
              });
            }}
          />
        </label>
        {usesUpperBoundOperator ? null : (
          <label className={styles.facetRangeField}>
            <span className={styles.facetHint}>And at most</span>
            <input
              ref={maximumRef}
              type="number"
              className={styles.filterSelect}
              value={maximum}
              inputMode="decimal"
              placeholder="No max"
              aria-label={`${facet.displayName} maximum`}
              onChange={(event) => {
                setMaximum(event.target.value);
                onRangeChange(facet.attributeCode, 'max', event.target.value);
              }}
            />
          </label>
        )}
      </div>
    </div>
  );
}

function ToggleFacet({
  facet,
  selectedAttrs,
  onToggleValue,
}: {
  facet: FacetDefinition;
  selectedAttrs: string[];
  onToggleValue: (code: string, value: string) => void;
}) {
  const countFor = (value: string) =>
    facet.values.find((item) => item.value.toLowerCase() === value)?.count ?? 0;

  return (
    <div className={styles.facetOptions} role="group" aria-label={facet.displayName}>
      {(['true', 'false'] as const).map((value) => (
        <label key={value} className={styles.facetCheckbox}>
          <input
            type="checkbox"
            checked={isSelected(selectedAttrs, facet.attributeCode, value)}
            onChange={() => onToggleValue(facet.attributeCode, value)}
          />
          <span>
            {value === 'true' ? 'Yes' : 'No'}
            <span className={styles.chipCount}> ({countFor(value)})</span>
          </span>
        </label>
      ))}
    </div>
  );
}

export function DynamicCategoryFilters({
  categoryCode,
  metadata,
  isLoading = false,
  error = null,
  onRetry,
  selectedBrands,
  onBrandToggle,
  onBrandClear,
  selectedMaxPrice,
  onMaxPriceChange,
  selectedAttrs,
  onToggleValue,
  onRangeChange,
  onTextChange,
  onReset,
  activeCount,
}: DynamicCategoryFiltersProps) {
  const brands = metadata?.brands ?? [];
  const priceOptions = metadata?.priceOptions ?? [];
  const facets = metadata?.facets ?? [];
  const hasAnyFilter = brands.length > 0 || priceOptions.length > 0 || facets.length > 0;
  const [filtersOpen, setFiltersOpen] = useState(false);

  return (
    <div className={styles.filterColumn}>
      <button
        type="button"
        className={styles.filterToggle}
        aria-expanded={filtersOpen}
        aria-controls="category-filters"
        onClick={() => setFiltersOpen((open) => !open)}
      >
        <Icon name="sliders" size={13} />
        Filters
        {activeCount > 0 ? <span className={styles.filterToggleCount}>{activeCount}</span> : null}
        <span className={styles.filterToggleAction}>{filtersOpen ? 'Hide' : 'Show'}</span>
      </button>

      <aside
        id="category-filters"
        className={`${styles.filterSide} ${filtersOpen ? styles.filterSideOpen : ''}`}
        aria-label="Category filters"
      >
      <div className={styles.filterGroup}>
        <span className={styles.filterLabel}>
          <Icon name="sliders" size={12} /> Filters
        </span>
        {isLoading ? (
          <p className={styles.facetHint} role="status">
            Loading filters…
          </p>
        ) : null}
        {error ? (
          <div role="alert">
            <p className={styles.facetHint}>{error.userMessage}</p>
            {onRetry ? (
              <Button variant="secondary" size="sm" onClick={onRetry}>
                Retry filters
              </Button>
            ) : null}
          </div>
        ) : null}
      </div>

      {!categoryCode ? (
        <p className={styles.facetHint}>
          Choose a category above first. Brands and specifications belong to that category, so the
          panel builds itself progressively: Category → optional Brand → Specifications.
        </p>
      ) : null}

      {categoryCode && !isLoading && !error && !hasAnyFilter ? (
        <p className={styles.facetHint}>
          No filters are declared for this category yet. The panel is built from the category schema,
          so it appears as soon as attributes are defined.
        </p>
      ) : null}

      {categoryCode && brands.length > 0 ? (
        <div className={styles.filterGroup}>
          <span className={styles.filterLabel}>
            <Icon name="search" size={12} /> Brand
          </span>
          <button
            type="button"
            className={`${styles.chipToggle} ${selectedBrands.length === 0 ? styles.chipActive : ''}`}
            aria-pressed={selectedBrands.length === 0}
            onClick={onBrandClear}
          >
            All brands
          </button>
          <div className={styles.facetOptions} role="group" aria-label="Brand">
            {brands.map((brand) => (
              <label key={brand} className={styles.facetCheckbox}>
                <input
                  type="checkbox"
                  checked={selectedBrands.includes(brand)}
                  onChange={() => onBrandToggle(brand)}
                />
                <span>{brand}</span>
              </label>
            ))}
          </div>
        </div>
      ) : null}

      {categoryCode && priceOptions.length > 0 ? (
        <div className={styles.filterGroup}>
          <span className={styles.filterLabel}>
            <Icon name="filter" size={12} /> Maximum price
          </span>
          <select
            value={selectedMaxPrice}
            onChange={(event) => onMaxPriceChange(event.target.value)}
            className={styles.filterSelect}
            aria-label="Select maximum price"
          >
            <option value="">Any price</option>
            {priceOptions.map((option) => (
              <option key={option} value={String(option)}>
                Up to {formatPrice(option, metadata?.currencyCode)}
              </option>
            ))}
          </select>
        </div>
      ) : null}

      {categoryCode && facets.length > 0 ? (
        <div className={styles.facetSection}>
          <span className={styles.filterGroupHeading}>Specifications</span>
          {facets.map((facet) => (
            <div key={facet.attributeCode} className={styles.facetGroup}>
              <span className={styles.facetTitle}>
                {facet.displayName}
                {facet.unit ? ` (${facet.unit})` : ''}
              </span>

              {facet.facetType === 'Range' ? (
                <RangeFacet
                  facet={facet}
                  selectedAttrs={selectedAttrs}
                  onRangeChange={onRangeChange}
                />
              ) : facet.facetType === 'Toggle' ? (
                <ToggleFacet
                  facet={facet}
                  selectedAttrs={selectedAttrs}
                  onToggleValue={onToggleValue}
                />
              ) : (
                <MultiSelectFacet
                  facet={facet}
                  selectedAttrs={selectedAttrs}
                  onToggleValue={onToggleValue}
                  onTextChange={onTextChange}
                />
              )}
            </div>
          ))}
        </div>
      ) : null}

      {activeCount > 0 ? (
        <Button
          variant="ghost"
          size="sm"
          onClick={onReset}
          iconLeft={<Icon name="x" size={13} />}
        >
          Clear filters ({activeCount})
        </Button>
      ) : null}
      </aside>
    </div>
  );
}
