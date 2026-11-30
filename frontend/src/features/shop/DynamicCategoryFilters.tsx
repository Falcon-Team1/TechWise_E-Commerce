import { Button } from '../../components/ui';
import { Icon } from '../../components/ui/Icon';
import type { CategoryFilterMetadata, FacetDefinition } from '../../lib/api/techwise';
import styles from './shop.module.css';

export interface DynamicCategoryFiltersProps {
  categoryCode: string;
  metadata?: CategoryFilterMetadata | null;
  selectedBrand: string;
  onBrandChange: (brand: string) => void;
  selectedMaxPrice: string;
  onMaxPriceChange: (maxPrice: string) => void;
  selectedAttrs: string[];
  onAttrChange: (code: string, value: string) => void;
  onReset: () => void;
  activeCount: number;
}

interface FilterGroupMapping {
  title: string;
  icon?: string;
  codes: string[];
}

const CATEGORY_GROUP_MAP: Record<string, FilterGroupMapping[]> = {
  smartphones: [
    { title: 'Battery', codes: ['battery_mah', 'battery_hours'] },
    { title: 'Camera', codes: ['main_camera_mp', 'front_camera_mp'] },
    { title: 'Memory', codes: ['ram_gb', 'storage_gb'] },
    { title: 'Screen', codes: ['screen_inches', 'resolution_width', 'refresh_hz', 'display_tech'] },
  ],
  laptops: [
    { title: 'Performance', codes: ['processor', 'ram_gb', 'storage_gb', 'gpu', 'gpu_tier'] },
    { title: 'Display', codes: ['screen_inches', 'resolution_width', 'refresh_hz'] },
    { title: 'Mobility', codes: ['battery_wh', 'weight_kg'] },
  ],
  headphones: [
    { title: 'Audio & Connectivity', codes: ['driver_mm', 'noise_cancelling'] },
    { title: 'Battery', codes: ['battery_hours'] },
  ],
  washing_machines: [
    { title: 'Capacity & Speed', codes: ['capacity_kg', 'spin_speed_rpm'] },
    { title: 'Cycles & Efficiency', codes: ['wash_cycle_minutes', 'energy_class', 'water_consumption_l', 'noise_db'] },
    { title: 'Smart Features', codes: ['wifi_enabled', 'steam_wash', 'mobile_app'] },
  ],
  clothing: [
    { title: 'Audience & Style', codes: ['gender', 'season'] },
    { title: 'Fit & Material', codes: ['size', 'material', 'color', 'weight_grams'] },
  ],
  tablets: [
    { title: 'Screen & Dimensions', codes: ['screen_inches', 'weight_g'] },
    { title: 'Memory & Power', codes: ['ram_gb', 'storage_gb', 'battery_mah'] },
  ],
  monitors: [
    { title: 'Display Specs', codes: ['screen_inches', 'resolution_width', 'refresh_hz'] },
  ],
  furniture: [
    { title: 'Dimensions', codes: ['width_cm', 'depth_cm', 'height_cm'] },
    { title: 'Material & Capacity', codes: ['material', 'weight_capacity_kg', 'assembly_required'] },
  ],
  beauty: [
    { title: 'Suitability', codes: ['skin_type', 'fragrance_free', 'cruelty_free'] },
    { title: 'Specifications', codes: ['volume_ml', 'spf'] },
  ],
};

function formatPriceEgp(amount: number): string {
  return `EGP ${amount.toLocaleString()}`;
}

export function DynamicCategoryFilters({
  categoryCode,
  metadata,
  selectedBrand,
  onBrandChange,
  selectedMaxPrice,
  onMaxPriceChange,
  selectedAttrs,
  onAttrChange,
  onReset,
  activeCount,
}: DynamicCategoryFiltersProps) {
  const attrValue = (code: string): string => {
    const found = selectedAttrs.find((item) => item.startsWith(`${code}:`));
    return found ? found.slice(code.length + 1) : '';
  };

  const brands = metadata?.brands ?? [];
  const priceOptions = metadata?.priceOptions ?? [];
  const facets = metadata?.facets ?? [];

  // Group facets according to category-specific nested groups
  const groupMappings = CATEGORY_GROUP_MAP[categoryCode.toLowerCase()] ?? [];
  const handledCodes = new Set<string>();

  const groups: { title: string; facets: FacetDefinition[] }[] = [];

  for (const mapping of groupMappings) {
    const matching = facets.filter((f) => mapping.codes.includes(f.attributeCode));
    if (matching.length > 0) {
      groups.push({ title: mapping.title, facets: matching });
      matching.forEach((f) => handledCodes.add(f.attributeCode));
    }
  }

  // Any remaining facets not in defined groups go to "Other specifications"
  const remaining = facets.filter((f) => !handledCodes.has(f.attributeCode));
  if (remaining.length > 0) {
    groups.push({
      title: groups.length > 0 ? 'Other specifications' : 'Category specifications',
      facets: remaining,
    });
  }

  return (
    <aside className={styles.filterSide} aria-label="Category filters">
      {/* Brand Filter derived from catalogue */}
      <div className={styles.filterGroup}>
        <span className={styles.filterLabel}>
          <Icon name="search" size={12} /> Brand
        </span>
        {brands.length > 0 ? (
          <select
            value={selectedBrand}
            onChange={(e) => onBrandChange(e.target.value)}
            className={styles.filterSelect}
            aria-label="Select brand"
          >
            <option value="">All Brands ({brands.length})</option>
            {brands.map((b) => (
              <option key={b} value={b}>
                {b}
              </option>
            ))}
          </select>
        ) : (
          <label className={styles.field}>
            <input
              type="text"
              value={selectedBrand}
              onChange={(e) => onBrandChange(e.target.value)}
              placeholder="Search brand"
            />
          </label>
        )}
      </div>

      {/* Maximum Price Dropdown derived from catalogue prices */}
      <div className={styles.filterGroup}>
        <span className={styles.filterLabel}>
          <Icon name="filter" size={12} /> Maximum price
        </span>
        <select
          value={selectedMaxPrice}
          onChange={(e) => onMaxPriceChange(e.target.value)}
          className={styles.filterSelect}
          aria-label="Select maximum price"
        >
          <option value="">Any price</option>
          {priceOptions.map((opt) => (
            <option key={opt} value={String(opt)}>
              Up to {formatPriceEgp(opt)}
            </option>
          ))}
        </select>
      </div>

      {/* Dynamic Category Facet Groups */}
      {groups.map((group) => (
        <div key={group.title} className={styles.facetSection}>
          <span className={styles.filterGroupHeading}>{group.title}</span>
          {group.facets.map((facet) => {
            const currentValue = attrValue(facet.attributeCode);

            if (facet.kind === 'number') {
              const options =
                facet.numericOptions && facet.numericOptions.length > 0
                  ? facet.numericOptions
                  : facet.min !== null && facet.max !== null && facet.min < facet.max
                    ? [facet.min, Math.round((facet.min + facet.max) / 2), facet.max]
                    : facet.min !== null
                      ? [facet.min]
                      : [];

              return (
                <div key={facet.attributeCode} className={styles.facetGroup}>
                  <span className={styles.facetTitle}>
                    {facet.displayName}
                    {facet.unit ? ` (${facet.unit})` : ''}
                  </span>
                  <select
                    value={currentValue}
                    onChange={(e) => onAttrChange(facet.attributeCode, e.target.value)}
                    className={styles.filterSelect}
                    aria-label={`${facet.displayName} minimum`}
                  >
                    <option value="">Any</option>
                    {options.map((val) => (
                      <option key={val} value={`gte:${val}`}>
                        {val}+ {facet.unit ?? ''}
                      </option>
                    ))}
                  </select>
                </div>
              );
            }

            if (facet.kind === 'boolean') {
              return (
                <div key={facet.attributeCode} className={styles.facetGroup}>
                  <span className={styles.facetTitle}>{facet.displayName}</span>
                  <select
                    value={currentValue}
                    onChange={(e) => onAttrChange(facet.attributeCode, e.target.value)}
                    className={styles.filterSelect}
                    aria-label={facet.displayName}
                  >
                    <option value="">Any</option>
                    <option value="eq:true">Yes / Supported</option>
                    <option value="eq:false">No</option>
                  </select>
                </div>
              );
            }

            // Text / categorical attribute
            return (
              <div key={facet.attributeCode} className={styles.facetGroup}>
                <span className={styles.facetTitle}>{facet.displayName}</span>
                <select
                  value={currentValue}
                  onChange={(e) => onAttrChange(facet.attributeCode, e.target.value)}
                  className={styles.filterSelect}
                  aria-label={facet.displayName}
                >
                  <option value="">Any</option>
                  {facet.values.map((v) => (
                    <option key={v.value} value={`eq:${v.value}`}>
                      {v.value} ({v.count})
                    </option>
                  ))}
                </select>
              </div>
            );
          })}
        </div>
      ))}

      {activeCount > 0 ? (
        <Button
          variant="ghost"
          size="sm"
          onClick={onReset}
          iconLeft={<Icon name="x" size={13} />}
          style={{ marginTop: 8 }}
        >
          Clear filters ({activeCount})
        </Button>
      ) : null}
    </aside>
  );
}
