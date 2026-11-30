import { useMemo, useState } from 'react';
import {
  Badge,
  Callout,
  Card,
  CardHeader,
  Container,
  EmptyState,
  ErrorState,
  Grid,
  LoadingState,
  PageHeader,
  PageSection,
  SectionHeader,
  SelectField,
} from '../components/ui';
import { useCompare } from '../features/shop/compareStore';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import {
  evaluateCompatibility,
  getCompatibilityAssertions,
  getProducts,
  type CompatibilityVerdict,
  type ProductSummary,
} from '../lib/api/techwise';

function toneFor(outcome: string): 'success' | 'danger' | 'warning' | 'info' {
  switch (outcome) {
    case 'Compatible':
      return 'success';
    case 'Incompatible':
      return 'danger';
    case 'Conditional':
      return 'warning';
    default:
      return 'info';
  }
}

function VerdictCard({ verdict }: { verdict: CompatibilityVerdict }) {
  return (
    <Card>
      <CardHeader
        kicker={verdict.relationshipType}
        title={`${verdict.subjectProductName} → ${verdict.targetProductName}`}
        action={<Badge tone={toneFor(verdict.outcome)}>{verdict.outcome}</Badge>}
      />
      <p className="text-sm">{verdict.explanation}</p>
      {verdict.conditions.length > 0 ? (
        <ul className="text-xs dim">
          {verdict.conditions.map((condition) => (
            <li key={condition}>{condition}</li>
          ))}
        </ul>
      ) : null}
      <p className="text-xs dim">
        {verdict.sourceReference ? `Source: ${verdict.sourceReference}` : 'No source recorded.'}
        {verdict.recordedAt ? ` · Recorded ${new Date(verdict.recordedAt).toLocaleDateString()}` : ''}
      </p>
    </Card>
  );
}

export function CompatibilityPage() {
  useDocumentTitle('Compatibility');
  const compare = useCompare();
  const [subjectOverride, setSubjectOverride] = useState('');
  const [targetOverride, setTargetOverride] = useState('');
  const [relationshipType, setRelationshipType] = useState('');

  const catalogue = useApiResource((signal) => getProducts({ pageSize: 100 }, signal));

  const options = useMemo<ProductSummary[]>(() => {
    const selected = compare.entries.map((entry) => ({
      productId: entry.productId,
      name: entry.name,
      brand: entry.brand,
      modelNumber: '',
      categoryCode: entry.categoryCode,
      categoryName: entry.categoryCode,
      referencePrice: null,
      currencyCode: '',
      keySpecs: [],
      reviews: { count: 0, averageRating: null },
      images: [],
    })) as ProductSummary[];

    const known = new Set(selected.map((item) => item.productId));
    return [...selected, ...(catalogue.data?.items ?? []).map((item) => item.product)
      .filter((item) => !known.has(item.productId))];
  }, [catalogue.data, compare.entries]);

  const subjectId = subjectOverride || compare.entries[0]?.productId || options[0]?.productId || '';
  const targetId = targetOverride
    || compare.entries.find((entry) => entry.productId !== subjectId)?.productId
    || options.find((item) => item.productId !== subjectId)?.productId
    || '';
  const enabled = Boolean(subjectId && targetId && subjectId !== targetId);
  const key = `${subjectId}|${targetId}|${relationshipType}`;

  const verdict = useApiResource(
    (signal) => evaluateCompatibility(subjectId, targetId, relationshipType || undefined, signal),
    { enabled, key },
  );
  const assertions = useApiResource((signal) => getCompatibilityAssertions(subjectId, signal), {
    enabled: Boolean(subjectId),
    key: subjectId,
  });

  const nameFor = (productId: string) =>
    options.find((item) => item.productId === productId)?.name ?? productId;

  return (
    <>
      <PageHeader
        eyebrow="Decide · directional evidence"
        title="Compatibility graph"
        lede="Verdicts come from recorded product assertions. An unasserted direction is Unknown, never incompatible, and a reverse direction is never inferred."
      />

      <Container>
        <Callout tone="info">
          This demo contains explicitly labelled compatibility rules, not manufacturer certification.
          Conditions are shown whenever a verdict depends on something the catalogue does not record.
        </Callout>

        <div style={{ marginTop: 18 }}>
          <Grid columns={3}>
            <SelectField
              label="Subject product"
              value={subjectId}
              onChange={(event) => setSubjectOverride(event.target.value)}
            >
              {options.map((option) => (
                <option key={option.productId} value={option.productId}>
                  {option.brand} {option.name}
                </option>
              ))}
            </SelectField>
            <SelectField
              label="Target product"
              value={targetId}
              onChange={(event) => setTargetOverride(event.target.value)}
            >
              {options.map((option) => (
                <option key={option.productId} value={option.productId}>
                  {option.brand} {option.name}
                </option>
              ))}
            </SelectField>
            <SelectField
              label="Relationship (optional)"
              value={relationshipType}
              onChange={(event) => setRelationshipType(event.target.value)}
            >
              <option value="">Any recorded relationship</option>
              <option value="works_with">works_with</option>
              <option value="pairs_with">pairs_with</option>
            </SelectField>
          </Grid>
        </div>

        {subjectId === targetId ? (
          <Callout tone="warning" title="Choose two different products">
            Compatibility is directional and only meaningful between two distinct products.
          </Callout>
        ) : null}

        {verdict.isLoading ? <LoadingState label="Evaluating direction…" /> : null}
        {verdict.error ? <ErrorState error={verdict.error} onRetry={() => void verdict.reload()} /> : null}
        {verdict.data ? (
          <div style={{ marginTop: 18 }}>
            <SectionHeader
              kicker={`${nameFor(verdict.data.subjectProductId)} → ${nameFor(verdict.data.targetProductId)}`}
              title="Verdict for this direction"
              description="Only the selected direction is evaluated."
            />
            <VerdictCard verdict={verdict.data} />
          </div>
        ) : null}
      </Container>

      <PageSection>
        <Container>
          <SectionHeader
            kicker={`${assertions.data?.length ?? 0} recorded`}
            title="Assertions involving the subject"
            description="Incoming and outgoing rows are listed with their direction preserved."
          />
          {assertions.isLoading ? <LoadingState label="Loading assertions…" /> : null}
          {assertions.error ? <ErrorState error={assertions.error} onRetry={() => void assertions.reload()} /> : null}
          {assertions.data?.length === 0 ? (
            <EmptyState
              icon="search"
              title="No assertions recorded"
              description="This product has no stored compatibility rows. Every direction involving it is Unknown."
            />
          ) : null}
          {assertions.data && assertions.data.length > 0 ? (
            <Grid columns={2}>
              {assertions.data.map((item, index) => (
                <VerdictCard key={`${item.subjectProductId}-${item.targetProductId}-${item.relationshipType}-${index}`} verdict={item} />
              ))}
            </Grid>
          ) : null}
        </Container>
      </PageSection>
    </>
  );
}
