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
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { search } from '../lib/api/techwise';
import { readableLabel } from '../lib/format/labels';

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

  const onSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = text.trim();
    setParams(trimmed ? { q: trimmed } : {}, { replace: true });
  };

  const interpretation = resource.data?.interpretation;
  const executedBy = resource.data?.executedBy;
  const aiAssisted = executedBy === 'ai-assisted+deterministic-validation';
  const deterministic = executedBy === 'deterministic-backend';
  const attributeConstraints = interpretation?.requirements.attributeConstraints ?? [];
  const requirementEntries = interpretation
    ? Object.entries(interpretation.requirements).filter(
        ([key, value]) =>
          key !== 'attributeConstraints'
          && key !== 'isEmpty'
          && value !== null
          && value !== false
          && value !== ''
          && !(Array.isArray(value) && value.length === 0),
      )
    : [];
  const noStructuredRequirement = interpretation
    ? requirementEntries.length === 0 && attributeConstraints.length === 0
    : false;

  const constraintValue = (constraint: (typeof attributeConstraints)[number]) => {
    if (constraint.textValue) {
      return constraint.textValue;
    }
    if (constraint.booleanValue !== null) {
      return constraint.booleanValue ? 'Yes' : 'No';
    }
    if (constraint.minValue !== null && constraint.maxValue !== null) {
      return `${constraint.minValue}–${constraint.maxValue}`;
    }
    if (constraint.minValue !== null) {
      return `At least ${constraint.minValue}`;
    }
    if (constraint.maxValue !== null) {
      return `At most ${constraint.maxValue}`;
    }
    return 'Recorded';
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
                    kicker={aiAssisted ? 'AI-assisted interpretation, deterministically validated' : 'Interpreted deterministically'}
                    title={`${resource.data?.results.total ?? 0} matching product${(resource.data?.results.total ?? 0) === 1 ? '' : 's'}`}
                    description={interpretation.explanation}
                  />

                  {resource.data && resource.data.results.items.length === 0 ? (
                    <EmptyState
                      title="Nothing satisfies every requirement"
                      description="Relax a constraint and search again. The interpretation below shows exactly what was enforced."
                    />
                  ) : null}

                  <div className={styles.grid3}>
                    {resource.data?.results.items.map((item) => (
                      <ProductCard key={item.product.productId} item={item} />
                    ))}
                  </div>
                </div>

                <aside className={styles.stack}>
                  <SectionHeader kicker="Interpretation" title="Structured requirements" description="These are the values applied to the catalogue." />
                  <ul className={styles.list}>
                    {interpretation.interpretedTerms.map((term) => (
                      <li key={`${term.term}-${term.meaning}`}>
                        <Chip>{term.term}</Chip> <span className="text-xs dim">{term.meaning}</span>
                      </li>
                    ))}
                  </ul>

                  <div className={styles.tableWrap}>
                    <table className={styles.table}>
                      <caption className="sr-only">Structured requirements extracted from the sentence</caption>
                      <tbody>
                        {requirementEntries.map(([key, value]) => (
                          <tr key={key}>
                            <th scope="row">
                              {key === 'categoryCode' ? 'Category' : key === 'queryText' ? 'Query' : readableLabel(key)}
                            </th>
                            <td>
                              {key === 'categoryCode' && typeof value === 'string'
                                ? readableLabel(value)
                                : typeof value === 'boolean'
                                  ? (value ? 'Yes' : 'No')
                                  : String(value)}
                            </td>
                          </tr>
                        ))}
                        {attributeConstraints.map((constraint) => (
                          <tr key={`constraint-${constraint.attributeCode}`}>
                            <th scope="row">{readableLabel(constraint.attributeCode)}</th>
                            <td>{constraintValue(constraint)}</td>
                          </tr>
                        ))}
                        {requirementEntries.length === 0 && attributeConstraints.length === 0 ? (
                          <tr>
                            <td>No hard constraint was recognised — all products are ranked.</td>
                          </tr>
                        ) : null}
                      </tbody>
                    </table>
                  </div>

                  {aiAssisted ? (
                    <p className={styles.note}>
                      An AI model proposed this interpretation. Deterministic rules then validated every value
                      against the catalogue before the query ran.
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
