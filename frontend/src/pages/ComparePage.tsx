import { Fragment, useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import {
  Button,
  ButtonLink,
  Container,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  LoadingState,
  PageHeader,
  PageSection,
  SectionHeader,
} from '../components/ui';
import { Icon } from '../components/ui/Icon';
import { DecisionAssistant } from '../features/shop/DecisionAssistant';
import { ProductImage } from '../features/shop/ProductImage';
import { selectPrimaryImage } from '../features/shop/productImageSelection';
import { setCompareEntries, useCompare } from '../features/shop/compareStore';
import compare from '../features/techwise/compare.module.css';
import shop from '../features/shop/shop.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { plural } from '../lib/format/labels';
import {
  compareProducts,
  getFilterMetadata,
  getProduct,
  getProducts,
  saveComparison,
  type CategoryFilterMetadata,
  type ComparisonAttribute,
  type ProductSummary,
} from '../lib/api/techwise';

function groupAttributes(attributes: ComparisonAttribute[]): { group: string; rows: ComparisonAttribute[] }[] {
  const groups: { group: string; rows: ComparisonAttribute[] }[] = [];

  for (const attribute of attributes) {
    const existing = groups.find((item) => item.group === attribute.group);

    if (existing) {
      existing.rows.push(attribute);
    } else {
      groups.push({ group: attribute.group, rows: [attribute] });
    }
  }

  return groups;
}

export function ComparePage() {
  useDocumentTitle('Compare products');
  const [params, setParams] = useSearchParams();
  const { entries, ids, add, remove, clear, limit } = useCompare();
  const { session } = useSession();
  const [pickerModalOpen, setPickerModalOpen] = useState(false);
  const [modalSearch, setModalSearch] = useState('');
  const [modalBrand, setModalBrand] = useState('');
  const [modalMaxPrice, setModalMaxPrice] = useState<number | undefined>(undefined);
  const [notice, setNotice] = useState<string | null>(null);
  const [differencesOnly, setDifferencesOnly] = useState(false);
  const [saveDialogOpen, setSaveDialogOpen] = useState(false);
  const [saveName, setSaveName] = useState('');
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [savedNotice, setSavedNotice] = useState<string | null>(null);

  // Deep links such as /compare?ids=a,b seed the persistent shortlist once.
  useEffect(() => {
    const queryIds = (params.get('ids') ?? '').split(',').map((value) => value.trim()).filter(Boolean);

    if (queryIds.length === 0) {
      return;
    }

    const current = entries.map((entry) => entry.productId);

    if (queryIds.length === current.length && queryIds.every((id) => current.includes(id))) {
      return;
    }

    let cancelled = false;

    void Promise.all(queryIds.map((id) => getProduct(id)))
      .then((products) => {
        if (cancelled) {
          return;
        }

        const categories = new Set(products.map((product) => product.categoryCode));

        if (categories.size > 1) {
          setNotice('Linked products come from different categories. Compare products from one category only.');
          setParams({}, { replace: true });
          return;
        }

        setCompareEntries(products.map((product) => ({
          productId: product.productId,
          name: product.name,
          brand: product.brand,
          categoryCode: product.categoryCode,
        })));
        setParams({}, { replace: true });
      })
      .catch(() => {
        if (!cancelled) {
          setNotice('One of the linked products could not be loaded. Remove it and add another.');
          setParams({}, { replace: true });
        }
      });

    return () => {
      cancelled = true;
    };
  }, [params, entries, setParams]);

  const comparison = useApiResource(
    (signal) => (ids.length >= 2 ? compareProducts(ids, signal) : Promise.resolve(null)),
    { key: ids.join(','), enabled: ids.length >= 2 },
  );

  const selectedCategory = entries[0]?.categoryCode;

  const filterMetadataResource = useApiResource(
    (signal) => (selectedCategory ? getFilterMetadata(selectedCategory, {}, signal) : Promise.resolve(null as CategoryFilterMetadata | null)),
    { key: `meta-${selectedCategory ?? 'none'}` },
  );

  const catalogue = useApiResource(
    (signal) => (pickerModalOpen && ids.length < limit
      ? getProducts({
        page: 1,
        pageSize: 60,
        sort: 'relevance',
        category: selectedCategory || undefined,
        brand: modalBrand || undefined,
        maxPrice: modalMaxPrice,
        query: modalSearch.trim() || undefined,
      }, signal)
      : Promise.resolve(null)),
    { key: `picker-modal-${selectedCategory ?? 'all'}-${modalBrand}-${modalMaxPrice ?? 'any'}-${modalSearch}-${pickerModalOpen}` },
  );

  const addProduct = (product: ProductSummary) => {
    setNotice(null);
    const outcome = add({
      productId: product.productId,
      name: product.name,
      brand: product.brand,
      categoryCode: product.categoryCode,
    });

    if (outcome === 'full') {
      setNotice(`You can compare up to ${limit} products. Remove one first.`);
    } else if (outcome === 'category') {
      setNotice('Compare products from the same category only. Clear the current selection first.');
    } else {
      setPickerModalOpen(false);
    }
  };

  const openSaveDialog = () => {
    const categoryLabel =
      comparison.data?.products[0]?.categoryName ?? selectedCategory?.replace(/_/g, ' ') ?? 'Product';

    setSaveName(`${categoryLabel} shortlist`);
    setSaveError(null);
    setSavedNotice(null);
    setSaveDialogOpen(true);
  };

  const confirmSave = async () => {
    const name = saveName.trim();

    if (name.length === 0) {
      return;
    }

    setSaving(true);
    setSaveError(null);

    try {
      const created = await saveComparison(name, ids);
      setSaveDialogOpen(false);
      setSavedNotice(
        `Saved “${created.name}” to your account. Open it again from Account → Saved comparisons.`,
      );
    } catch (error) {
      setSaveError(
        error instanceof Error ? error.message : 'The comparison could not be saved.',
      );
    } finally {
      setSaving(false);
    }
  };

  const groups = comparison.data ? groupAttributes(comparison.data.attributes) : [];
  const visibleGroups = differencesOnly
    ? groups.map((group) => ({ ...group, rows: group.rows.filter((row) => row.hasDifference) })).filter((group) => group.rows.length > 0)
    : groups;

  const similarities = comparison.data
    ? comparison.data.attributes.filter((row) => !row.hasDifference && row.group === 'Specifications').slice(0, 5)
    : [];

  const availableCandidates = useMemo(() => {
    return catalogue.data?.items.filter((item) => !ids.includes(item.product.productId)) ?? [];
  }, [catalogue.data?.items, ids]);

  const canAddMore = ids.length < limit;

  return (
    <>
      <PageHeader
        eyebrow="Compare"
        title={ids.length > 0 ? `${ids.length} product${ids.length === 1 ? '' : 's'} side by side` : 'Compare on recorded facts'}
        lede="Compare two to four products from the same category. Differences are highlighted, missing facts stay visible, and the inline decision panel explains the trade-offs behind any recommendation."
        actions={
          ids.length > 0 ? (
            <div style={{ display: 'flex', gap: 10, alignItems: 'center', flexWrap: 'wrap' }}>
              {ids.length >= 2 ? (
                session ? (
                  <Button variant="primary" onClick={openSaveDialog} iconLeft={<Icon name="plus" size={15} />}>
                    Save comparison
                  </Button>
                ) : (
                  <ButtonLink to="/sign-in" size="sm" variant="primary">
                    Sign in to save
                  </ButtonLink>
                )
              ) : null}
              <ButtonLink to="/account" size="sm" variant="secondary">
                My comparisons
              </ButtonLink>
              <Button variant="secondary" onClick={clear} iconLeft={<Icon name="refresh" size={15} />}>
                Clear selection
              </Button>
            </div>
          ) : undefined
        }
      />

      <PageSection>
        <Container>
          {notice ? (
            <p className={shop.note} data-tone="warn" style={{ marginBottom: 16 }}>
              {notice}
            </p>
          ) : null}

          {savedNotice ? (
            <p className={shop.note} style={{ marginBottom: 16 }}>
              {savedNotice}
            </p>
          ) : null}

          {ids.length < 2 ? (
            <EmptyState
              icon="columns"
              title="Select at least two products"
              description={selectedCategory
                ? `You have selected 1 product in ${selectedCategory.replace(/_/g, ' ')}. Add another product from this category to compare.`
                : 'The comparison matrix appears once two products are selected. A single product is not a comparison.'}
              action={
                <div style={{ display: 'flex', gap: 12 }}>
                  <Button variant="primary" onClick={() => setPickerModalOpen(true)} iconLeft={<Icon name="plus" size={15} />}>
                    Add product
                  </Button>
                  <ButtonLink to="/hardware" size="sm" variant="secondary">Browse products</ButtonLink>
                </div>
              }
            />
          ) : null}

          {ids.length >= 2 && comparison.isLoading ? <LoadingState label="Comparing products…" /> : null}
          {ids.length >= 2 && comparison.error ? (
            <ErrorState
              error={comparison.error}
              title="The comparison could not be built"
              description={
                comparison.error.status === 404
                  ? 'One of the selected products does not exist. Remove it and compare again.'
                  : undefined
              }
              onRetry={() => void comparison.reload()}
            />
          ) : null}

          {comparison.data ? (
            <>
              <SectionHeader
                kicker={`${comparison.data.products.length} of ${limit} products`}
                title="What differs, what matches"
                description="Grouped by identity, price, recorded specifications, trust, and compatibility."
                action={
                  <div style={{ display: 'flex', gap: 14, alignItems: 'center' }}>
                    {canAddMore ? (
                      <Button size="sm" variant="secondary" onClick={() => setPickerModalOpen(true)} iconLeft={<Icon name="plus" size={14} />}>
                        Add product ({limit - ids.length} left)
                      </Button>
                    ) : null}
                    <label className={shop.sortRow}>
                      <input
                        type="checkbox"
                        checked={differencesOnly}
                        onChange={(event) => setDifferencesOnly(event.target.checked)}
                      />
                      Differences only
                    </label>
                  </div>
                }
              />

              <div className={compare.tableWrap}>
                <table className={compare.table}>
                  <caption>
                    Compared from recorded product facts. {plural(comparison.data.notices.length, 'note')} below.
                  </caption>
                  <thead>
                    <tr>
                      <th scope="col">Attribute</th>
                      {comparison.data.products.map((product) => (
                        <th scope="col" key={product.productId}>
                          <div className={compare.productHead}>
                            <ProductImage
                              categoryCode={product.categoryCode}
                              categoryName={product.categoryName}
                              brand={product.brand}
                              name={product.name}
                              image={selectPrimaryImage(product.images)}
                              showProvenance={false}
                              className={compare.hero}
                            />
                            <Link to={`/product/${product.productId}`}>{product.name}</Link>
                            <span className="text-xs dim">
                              {product.brand} · {product.modelNumber}
                            </span>
                            <button type="button" className={compare.removeLink} onClick={() => remove(product.productId)}>
                              Remove
                            </button>
                          </div>
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {visibleGroups.map((group) => (
                      <Fragment key={group.group}>
                        <tr className={compare.groupRow}>
                          <th scope="colgroup" colSpan={comparison.data!.products.length + 1}>
                            {group.group}
                          </th>
                        </tr>
                        {group.rows.map((row) => (
                          <tr key={row.attributeCode} className={row.hasDifference ? compare.difference : undefined}>
                            <th scope="row">
                              {row.displayName}
                              {row.hasDifference ? <span className={compare.verify}>differs</span> : null}
                            </th>
                            {row.values.map((value, index) => (
                              <td key={`${row.attributeCode}-${index}`}>
                                {value.isMissing ? (
                                  <span className={compare.missing}>{value.displayValue ?? 'Not recorded'}</span>
                                ) : (
                                  <>
                                    {value.displayValue ?? '—'}
                                    {value.verificationStatus !== 'Derived' ? (
                                      <span className={compare.verify} title={`Verification: ${value.verificationStatus}`}>
                                        {value.verificationStatus}
                                      </span>
                                    ) : null}
                                  </>
                                )}
                              </td>
                            ))}
                          </tr>
                        ))}
                      </Fragment>
                    ))}
                  </tbody>
                </table>
              </div>

              {similarities.length > 0 ? (
                <div style={{ marginTop: 16 }}>
                  <span className={shop.resultLabel}>Similarities</span>
                  <ul className={shop.hintText} style={{ marginTop: 6, listStyle: 'none', padding: 0 }}>
                    {similarities.map((row) => (
                      <li key={row.attributeCode} className="text-xs dim">
                        <b>{row.displayName}:</b> {row.values[0]?.displayValue ?? '—'}
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}

              {comparison.data.notices.length > 0 ? (
                <ul className={shop.hintText} style={{ marginTop: 14, listStyle: 'disc', paddingLeft: 20 }}>
                  {comparison.data.notices.map((item) => (
                    <li key={item} className="text-xs dim">{item}</li>
                  ))}
                </ul>
              ) : null}

              {/* Help Me Choose immediately follows What Differs / What Matches */}
              <DecisionAssistant
                productIds={ids}
                categoryCode={comparison.data.products[0]?.categoryCode ?? 'general'}
              />

              <p className={shop.note} data-tone="warn" style={{ marginTop: 20 }}>
                A recommendation is conditional on the answers you give above. Change a priority and
                the order can change; it is not a universal verdict or a purchase. Recorded facts,
                unknown values and compatibility limits remain visible alongside it.
              </p>
            </>
          ) : null}
        </Container>
      </PageSection>

      <Dialog
        open={saveDialogOpen}
        onClose={() => setSaveDialogOpen(false)}
        title="Save this comparison"
        description="The shortlist is stored for your account. Reopening it rebuilds the matrix from the current recorded facts."
      >
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <label style={{ display: 'flex', flexDirection: 'column', gap: 6, fontWeight: 600 }}>
            Name
            <Input
              value={saveName}
              onChange={(event) => setSaveName(event.target.value)}
              maxLength={200}
              autoFocus
              aria-label="Saved comparison name"
            />
          </label>

          <p className="text-xs dim" style={{ margin: 0 }}>
            Only products you selected for comparison are saved. Anonymous comparisons remain in the
            browser and are never uploaded automatically.
          </p>

          {saveError ? (
            <p className={shop.note} data-tone="warn" style={{ margin: 0 }}>
              {saveError}
            </p>
          ) : null}

          <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end' }}>
            <Button variant="ghost" onClick={() => setSaveDialogOpen(false)}>
              Cancel
            </Button>
            <Button loading={saving} disabled={saveName.trim().length === 0} onClick={() => void confirmSave()}>
              Save comparison
            </Button>
          </div>
        </div>
      </Dialog>

      {/* Accessible Same-Category Product Picker Dialog */}
      <Dialog
        open={pickerModalOpen}
        onClose={() => setPickerModalOpen(false)}
        title={selectedCategory ? `Add to comparison (${selectedCategory.replace(/_/g, ' ')})` : 'Add product to compare'}
        description={selectedCategory
          ? 'Comparison requires products from the same category. Search or filter from the catalogue below.'
          : 'Choose a product to start or add to the comparison.'}
        size="wide"
      >
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          {/* Borderless Search Box */}
          <div className={compare.modalSearchBox}>
            <Icon name="search" size={16} />
            <input
              type="search"
              className={compare.modalSearchInput}
              value={modalSearch}
              onChange={(e) => setModalSearch(e.target.value)}
              placeholder={`Search ${selectedCategory ? selectedCategory.replace(/_/g, ' ') : 'catalogue'} by brand or model...`}
              aria-label="Search products to add to comparison"
            />
            {modalSearch ? (
              <button
                type="button"
                onClick={() => setModalSearch('')}
                aria-label="Clear search"
                style={{ background: 'none', border: 'none', cursor: 'pointer', color: 'var(--ink-3)' }}
              >
                ×
              </button>
            ) : null}
          </div>

          {/* Quick Filters: Brand & Max Price derived from DB Filter Metadata */}
          <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}>
            {filterMetadataResource.data?.brands && filterMetadataResource.data.brands.length > 0 ? (
              <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                <label htmlFor="modal-brand-select" className="text-xs" style={{ fontWeight: 600, color: 'var(--ink-3)' }}>
                  Brand:
                </label>
                <select
                  id="modal-brand-select"
                  className={shop.filterSelect}
                  style={{ minWidth: 140, padding: '6px 10px' }}
                  value={modalBrand}
                  onChange={(e) => setModalBrand(e.target.value)}
                >
                  <option value="">All brands</option>
                  {filterMetadataResource.data.brands.map((b) => (
                    <option key={b} value={b}>{b}</option>
                  ))}
                </select>
              </div>
            ) : null}

            {filterMetadataResource.data?.priceOptions && filterMetadataResource.data.priceOptions.length > 0 ? (
              <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                <label htmlFor="modal-price-select" className="text-xs" style={{ fontWeight: 600, color: 'var(--ink-3)' }}>
                  Max Price:
                </label>
                <select
                  id="modal-price-select"
                  className={shop.filterSelect}
                  style={{ minWidth: 140, padding: '6px 10px' }}
                  value={modalMaxPrice ?? ''}
                  onChange={(e) => setModalMaxPrice(e.target.value ? Number(e.target.value) : undefined)}
                >
                  <option value="">No limit</option>
                  {filterMetadataResource.data.priceOptions.map((t: number) => (
                    <option key={t} value={t}>Up to EGP {t.toLocaleString()}</option>
                  ))}
                </select>
              </div>
            ) : null}

            {(modalBrand || modalMaxPrice || modalSearch) ? (
              <Button
                size="sm"
                variant="ghost"
                onClick={() => {
                  setModalBrand('');
                  setModalMaxPrice(undefined);
                  setModalSearch('');
                }}
              >
                Reset filters
              </Button>
            ) : null}
          </div>

          {/* Product Cards Grid */}
          {catalogue.isLoading ? <LoadingState label="Loading catalogue products…" /> : null}
          {catalogue.error ? <ErrorState error={catalogue.error} onRetry={() => void catalogue.reload()} /> : null}

          {availableCandidates.length > 0 ? (
            <div className={compare.modalProductGrid}>
              {availableCandidates.map((item) => (
                <div key={item.product.productId} className={compare.modalProductCard}>
                  <ProductImage
                    categoryCode={item.product.categoryCode}
                    categoryName={item.product.categoryName}
                    brand={item.product.brand}
                    name={item.product.name}
                    image={selectPrimaryImage(item.product.images)}
                    showProvenance={false}
                    className={compare.modalProductImage}
                  />
                  <div className={compare.modalProductInfo}>
                    <span className={compare.modalProductBrand}>{item.product.brand}</span>
                    <h4 className={compare.modalProductTitle}>{item.product.name}</h4>
                    <span className={compare.modalProductPrice}>
                      {item.product.referencePrice !== null
                        ? `${item.product.currencyCode} ${item.product.referencePrice.toLocaleString()}`
                        : 'Price not recorded'}
                    </span>
                  </div>
                  <Button
                    size="sm"
                    variant="primary"
                    onClick={() => addProduct(item.product)}
                    iconLeft={<Icon name="plus" size={13} />}
                  >
                    Add
                  </Button>
                </div>
              ))}
            </div>
          ) : (
            catalogue.data && !catalogue.isLoading ? (
              <p className={shop.hintText} style={{ textAlign: 'center', padding: '24px 0' }}>
                No compatible products match your criteria in {selectedCategory ? selectedCategory.replace(/_/g, ' ') : 'this category'}.
              </p>
            ) : null
          )}
        </div>
      </Dialog>
    </>
  );
}
