import { useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  Button,
  Container,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
  PageSection,
  SectionHeader,
} from '../components/ui';
import { Icon } from '../components/ui/Icon';
import { Chip } from '../features/techwise/components';
import { ProductCard } from '../features/shop/ProductCard';
import { DiscoveryCard } from '../features/shop/DiscoveryCard';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { ApiError } from '../lib/api/errors';
import {
  refineSearch,
  search,
  type SearchResponse,
  type StructuredRequirements,
} from '../lib/api/techwise';
import { readableLabel } from '../lib/format/labels';

/** The requirement fields that can be removed one by one from the interpretation panel. */
const editableKeys = [
  'categoryCode',
  'brand',
  'queryText',
  'minPrice',
  'maxPrice',
  'minRamGb',
  'minStorageGb',
  'minGpuTier',
  'minResolutionWidth',
  'minRefreshHz',
  'minBatteryWh',
  'maxWeightKg',
  'requiresNoiseCancelling',
] as const satisfies readonly (keyof StructuredRequirements)[];

type EditableKey = (typeof editableKeys)[number];

const emptyRequirements: StructuredRequirements = {
  categoryCode: null,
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
  attributeConstraints: [],
};

const fallbackLabels: Record<string, string> = {
  'no-provider-key': 'No AI provider is configured, so the deterministic parser interpreted this sentence.',
  'empty-query': 'The sentence was empty, so the deterministic parser ran.',
  'empty-schema': 'The catalogue schema is empty, so the deterministic parser ran.',
  'provider-timeout': 'The AI provider did not answer in time, so the deterministic parser ran.',
  'provider-error': 'The AI provider failed, so the deterministic parser ran.',
  'malformed-response': 'The AI reply was not a usable plan, so the deterministic parser ran.',
  'validator-rejected': 'The AI plan referenced a field, value or category the catalogue does not allow, so the deterministic parser ran.',
  'no-structural-signal': 'The AI reply carried no usable filter, so the deterministic parser ran.',
};

export function SearchPage() {
  useDocumentTitle('Search');
  const [params, setParams] = useSearchParams();
  const initial = params.get('q') ?? '';
  const submitted = initial;
  const [text, setText] = useState(initial);
  const resource = useApiResource(
    (signal) => (submitted.trim() ? search(submitted.trim(), 1, 20, signal) : Promise.resolve(null)),
    { key: submitted },
  );

  // Edits and refinements belong to one search response. Pairing them with the response they came
  // from means a new search starts from the fresh interpretation without an effect that resets
  // state after render.
  const base = resource.data ?? null;
  const [editState, setEditState] = useState<{
    base: SearchResponse | null;
    requirements: StructuredRequirements | null;
  }>({ base: null, requirements: null });
  const [refinedState, setRefinedState] = useState<{
    base: SearchResponse | null;
    response: SearchResponse | null;
  }>({ base: null, response: null });
  const [isRefining, setIsRefining] = useState(false);
  const [refineError, setRefineError] = useState<ApiError | null>(null);

  const edited =
    editState.base === base ? editState.requirements : base?.interpretation.requirements ?? null;
  const refined = refinedState.base === base ? refinedState.response : null;

  const setEdited = (
    value:
      | StructuredRequirements
      | null
      | ((previous: StructuredRequirements | null) => StructuredRequirements | null),
  ) =>
    setEditState((previous) => {
      const current =
        previous.base === base ? previous.requirements : base?.interpretation.requirements ?? null;
      return {
        base,
        requirements: typeof value === 'function' ? value(current) : value,
      };
    });

  const setRefined = (response: SearchResponse | null) =>
    setRefinedState({ base, response });

  const onSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = text.trim();
    setRefineError(null);
    setParams(trimmed ? { q: trimmed } : {}, { replace: true });
  };

  const data = refined ?? resource.data;
  const interpretation = data?.interpretation;
  const executedBy = data?.executedBy;
  const aiAssisted = executedBy?.startsWith('ai-assisted') ?? false;
  const deterministic = executedBy === 'deterministic-backend';
  const exactMatch = executedBy?.includes('exact-match') ?? false;
  const fallbackReason = data?.fallbackReason ?? null;
  const fallbackNote = fallbackReason ? fallbackLabels[fallbackReason] ?? fallbackReason : null;
  const discoveryGroups = data?.discovery?.groups ?? [];
  const discoveryIds = new Set(
    discoveryGroups.flatMap((group) => group.items.map((card) => card.productId)),
  );
  const otherResults = (data?.results.items ?? []).filter(
    (item) => !discoveryIds.has(item.product.productId),
  );
  const attributeConstraints = edited?.attributeConstraints ?? [];
  const requirementEntries = edited
    ? (Object.entries(edited) as [string, unknown][]).filter(
        ([key, value]) =>
          key !== 'attributeConstraints'
          && key !== 'isEmpty'
          && (editableKeys as readonly string[]).includes(key)
          && value !== null
          && value !== false
          && value !== ''
          && !(Array.isArray(value) && value.length === 0),
      )
    : [];
  const noStructuredRequirement =
    requirementEntries.length === 0 && attributeConstraints.length === 0;
  const isDirty =
    edited !== null
    && interpretation !== undefined
    && JSON.stringify(edited) !== JSON.stringify(interpretation.requirements);

  const updateEdited = (patch: Partial<StructuredRequirements>) =>
    setEdited((previous) => (previous ? { ...previous, ...patch } : previous));

  const removeEntry = (key: string) => {
    const field = key as EditableKey;
    updateEdited({ [field]: null } as Partial<StructuredRequirements>);
  };

  const removeConstraint = (index: number) =>
    setEdited((previous) =>
      previous
        ? {
            ...previous,
            attributeConstraints: (previous.attributeConstraints ?? []).filter(
              (_, position) => position !== index,
            ),
          }
        : previous,
    );

  const clearAll = () => setEdited({ ...emptyRequirements });

  const applyEdits = async () => {
    if (!edited) {
      return;
    }

    setIsRefining(true);
    setRefineError(null);

    try {
      const result = await refineSearch(edited, aiAssisted);
      setRefined(result);
      setEdited(result.interpretation.requirements);
    } catch (error) {
      setRefineError(
        error instanceof ApiError
          ? error
          : new ApiError({
              kind: 'network',
              message: error instanceof Error ? error.message : 'The edited search could not run.',
              cause: error,
            }),
      );
    } finally {
      setIsRefining(false);
    }
  };

  return (
    <>
      <PageHeader
        eyebrow="Discover"
        title="Search by intent"
        lede="A sentence becomes structured requirements. The requirements are shown to you before you trust the results, and every filter is applied to the stored catalogue."
      />

      <Container>
        <form className={styles.searchBar} role="search" onSubmit={onSubmit}>
          <Icon name="search" size={18} />
          <input
            className={styles.searchInput}
            type="search"
            value={text}
            onChange={(event) => setText(event.target.value)}
            placeholder="e.g. lightweight laptop for programming, or a monitor under £300"
            aria-label="Search requirements"
          />
          <Button type="submit" size="sm" loading={resource.isRefreshing}>Search</Button>
        </form>
      </Container>

      {submitted ? (
        <PageSection>
          <Container>
            {resource.isLoading ? <LoadingState label="Interpreting and searching…" /> : null}
            {resource.error ? <ErrorState error={resource.error} onRetry={() => void resource.reload()} /> : null}

            {interpretation ? (
              <div className={styles.twoCol}>
                <div className={styles.stack}>
                  <SectionHeader
                    kicker={
                      exactMatch
                        ? 'Exact catalogue lookup · no AI provider called'
                        : aiAssisted
                          ? 'AI-interpreted, catalogue-validated, executed in SQL'
                          : 'Interpreted deterministically'
                    }
                    title={`${data?.results.total ?? 0} matching product${(data?.results.total ?? 0) === 1 ? '' : 's'}`}
                    description={interpretation.explanation}
                  />

                  {fallbackNote ? (
                    <p className={styles.note} data-tone="warn">
                      {fallbackNote} The requirements below are exactly what the catalogue applied; no filter
                      was guessed.
                    </p>
                  ) : null}

                  {data && data.results.items.length === 0 ? (
                    <EmptyState
                      title="Nothing satisfies every requirement"
                      description="Remove a requirement below and apply the edited filters, or search again with a broader sentence."
                    />
                  ) : null}

                  {discoveryGroups.length > 0 ? (
                    <div className={styles.stack} aria-label="Recommended products">
                      {data?.discovery?.requestedNeeds?.length ? (
                        <p className={styles.note}>
                          Needs read from your request: {data.discovery.requestedNeeds.join(' · ')}
                        </p>
                      ) : null}

                      {data?.discovery?.note ? (
                        <p className={styles.note} data-tone="warn">
                          {data.discovery.note}
                        </p>
                      ) : null}

                      {discoveryGroups.map((group) => (
                        <section key={group.key} aria-label={group.title}>
                          <SectionHeader
                            kicker={group.key === 'specialist' ? 'Specialist alternatives' : 'First group'}
                            title={group.title}
                            description={group.explanation}
                          />
                          <div className={styles.grid3}>
                            {group.items.map((card) => (
                              <DiscoveryCard key={`${group.key}-${card.productId}`} card={card} />
                            ))}
                          </div>
                        </section>
                      ))}

                      {otherResults.length > 0 ? (
                        <section aria-label="Other eligible products">
                          <SectionHeader
                            kicker="Still eligible"
                            title="Other matching products"
                            description="These also satisfy every hard requirement; they are not repeated from the recommendations above."
                          />
                          <div className={styles.grid3}>
                            {otherResults.map((item) => (
                              <ProductCard key={item.product.productId} item={item} />
                            ))}
                          </div>
                        </section>
                      ) : null}
                    </div>
                  ) : (
                    <div className={styles.grid3}>
                      {data?.results.items.map((item) => (
                        <ProductCard key={item.product.productId} item={item} />
                      ))}
                    </div>
                  )}
                </div>

                <aside className={styles.stack}>
                  <SectionHeader
                    kicker="Interpreted as"
                    title="Structured requirements"
                    description="Remove any requirement and rerun the same typed catalogue query. Editing never asks a model to reinterpret the sentence."
                  />

                  <ul className={styles.list}>
                    {interpretation.interpretedTerms.map((term) => (
                      <li key={`${term.term}-${term.meaning}`}>
                        <Chip>{term.term}</Chip> <span className="text-xs dim">{term.meaning}</span>
                      </li>
                    ))}
                  </ul>

                  <div className={styles.tableWrap}>
                    <table className={styles.table}>
                      <caption className="sr-only">Editable structured requirements extracted from the sentence</caption>
                      <tbody>
                        {requirementEntries.map(([key, value]) => (
                          <tr key={key}>
                            <th scope="row">
                              {key === 'categoryCode' ? 'Category' : key === 'queryText' ? 'Query' : readableLabel(key)}
                            </th>
                            <td>
                              <span>
                                {key === 'categoryCode' && typeof value === 'string'
                                  ? readableLabel(value)
                                  : typeof value === 'boolean'
                                    ? (value ? 'Yes' : 'No')
                                    : String(value)}
                              </span>{' '}
                              <button
                                type="button"
                                className={styles.chipRemove}
                                aria-label={`Remove ${readableLabel(key)} requirement`}
                                onClick={() => removeEntry(key)}
                              >
                                ×
                              </button>
                            </td>
                          </tr>
                        ))}
                        {attributeConstraints.map((constraint, index) => (
                          <tr key={`constraint-${constraint.attributeCode}-${index}`}>
                            <th scope="row">{readableLabel(constraint.attributeCode)}</th>
                            <td>
                              <span>{constraintValue(constraint)}</span>{' '}
                              <button
                                type="button"
                                className={styles.chipRemove}
                                aria-label={`Remove ${readableLabel(constraint.attributeCode)} requirement`}
                                onClick={() => removeConstraint(index)}
                              >
                                ×
                              </button>
                            </td>
                          </tr>
                        ))}
                        {requirementEntries.length === 0 && attributeConstraints.length === 0 ? (
                          <tr>
                            <td>No hard constraint is applied — all products are ranked.</td>
                          </tr>
                        ) : null}
                      </tbody>
                    </table>
                  </div>

                  <div className={styles.inlineActions}>
                    <Button
                      type="button"
                      size="sm"
                      loading={isRefining}
                      disabled={!isDirty}
                      onClick={() => void applyEdits()}
                    >
                      Apply edited filters
                    </Button>
                    <Button
                      type="button"
                      size="sm"
                      variant="ghost"
                      onClick={clearAll}
                      disabled={noStructuredRequirement}
                    >
                      Clear all
                    </Button>
                  </div>

                  {refineError ? <ErrorState error={refineError} title="The edited search failed" /> : null}

                  {exactMatch ? (
                    <p className={styles.note}>
                      This was a traditional catalogue lookup by product name, model number, or SKU. It
                      was answered directly from stored products, so no AI provider was called.
                    </p>
                  ) : aiAssisted ? (
                    <p className={styles.note}>
                      An AI model interpreted the sentence using the live catalogue fields, including recorded
                      facts that were never mapped to a normalized attribute. The backend validated every
                      category, brand, field and value before running the SQL filter.
                    </p>
                  ) : deterministic && noStructuredRequirement ? (
                    <p className={styles.note} data-tone="warn">
                      No structured requirement was recognised, so no filter was guessed. Every published
                      product is ranked instead.
                    </p>
                  ) : deterministic ? (
                    <p className={styles.note}>
                      This search used deterministic rules, not a generative model. The requirements above
                      are exactly what the catalogue applied.
                    </p>
                  ) : null}
                </aside>
              </div>
            ) : null}
          </Container>
        </PageSection>
      ) : (
        <PageSection>
          <Container>
            <EmptyState
              icon="search"
              title="Describe the product you need"
              description="Include a budget, a category, or the specs that matter. Only facts recorded in the catalogue become hard constraints."
            />
          </Container>
        </PageSection>
      )}
    </>
  );
}

function constraintValue(constraint: NonNullable<StructuredRequirements['attributeConstraints']>[number]) {
  if (constraint.textValue) {
    return constraint.textValue;
  }
  if (constraint.booleanValue !== null) {
    return constraint.booleanValue ? 'Yes' : 'No';
  }

  const operator = constraint.operator?.toLowerCase();
  const symbol =
    operator === 'gt'
      ? '>'
      : operator === 'gte'
        ? '≥'
        : operator === 'lt'
          ? '<'
          : operator === 'lte'
            ? '≤'
            : operator === 'eq'
              ? '='
              : null;

  if (symbol && constraint.minValue !== null) {
    return `${symbol} ${constraint.minValue}`;
  }
  if (constraint.minValue !== null && constraint.maxValue !== null) {
    return `${constraint.minValue}–${constraint.maxValue}`;
  }
  if (constraint.minValue !== null) {
    return `≥ ${constraint.minValue}`;
  }
  if (constraint.maxValue !== null) {
    return `≤ ${constraint.maxValue}`;
  }
  return 'Recorded';
}
