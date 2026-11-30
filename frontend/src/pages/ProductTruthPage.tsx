import { useParams } from 'react-router-dom';
import {
  Badge,
  Card,
  CardHeader,
  Container,
  LoadingState,
  PageHeader,
  PageSection,
  ErrorState,
  SectionHeader,
} from '../components/ui';
import { FactTable } from '../features/techwise/components';
import { TruthWritePanel } from '../features/techwise/TruthWritePanel';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { canReview } from '../lib/auth/roles';
import { getProductTruth } from '../lib/api/techwise';
import { plural } from '../lib/format/labels';

export function ProductTruthPage() {
  const { id = '' } = useParams();
  const { session } = useSession();
  useDocumentTitle('Product truth');
  const truth = useApiResource((signal) => getProductTruth(id, signal), { key: id });

  return (
    <>
      <PageHeader
        eyebrow="Understand"
        title="Product truth layer"
        lede="Each fact lists the class of producer that supplied it, its verification state, confidence, source, and any linked evidence. AI never writes these rows as verified truth."
      />

      <Container>
        {truth.isLoading ? <LoadingState label="Loading provenance…" /> : null}
        {truth.error ? (
          <ErrorState error={truth.error} onRetry={() => void truth.reload()} />
        ) : null}
        {truth.data ? (
          <div className={styles.stack}>
            <p className={styles.note} data-tone="warn">{truth.data.dataQualityNotice}</p>
            <FactTable facts={truth.data.facts} />

            <Card>
              <CardHeader
                kicker="Conflicts"
                title={`${plural(truth.data.conflicts.length, 'recorded conflict')}`}
                description="Both values remain on record. The platform does not pick a winner behind the scenes."
              />
              {truth.data.conflicts.length === 0 ? (
                <p className="text-sm dim">No conflicting fact pairs are recorded for this product.</p>
              ) : (
                <ul className={styles.list}>
                  {truth.data.conflicts.map((conflict) => {
                    const subject = truth.data?.facts.find((fact) => fact.productFactId === conflict.productFactId);

                    return (
                      <li key={conflict.informationConflictId} className={styles.optionRow}>
                        <div className={styles.optionHead}>
                          <span>{subject?.displayName ?? subject?.factName ?? conflict.otherFactName}</span>
                          <Badge tone={conflict.resolutionStatusCode ? 'success' : 'warning'}>
                            {conflict.resolutionStatusCode ?? 'Unresolved'}
                          </Badge>
                        </div>
                        <p className="text-sm">
                          Recorded: <b>{subject?.value ?? '—'}</b> · Conflicting: <b>{conflict.otherValue ?? '—'}</b>
                        </p>
                        <p className="text-sm dim">{conflict.description}</p>
                        <span className="text-xs dim">Detected {new Date(conflict.detectedAt).toLocaleString()}</span>
                      </li>
                    );
                  })}
                </ul>
              )}
            </Card>

            {canReview(session?.user.roles) ? (
              <TruthWritePanel
                productId={id}
                facts={truth.data.facts}
                onSaved={() => truth.reload()}
              />
            ) : null}
          </div>
        ) : null}
      </Container>

      <PageSection tight>
        <Container>
          <SectionHeader
            kicker="Data quality"
            title="Why provenance is shown this way"
            description="Verification classes are stored backend values, not browser guesses. A demo producer marks the seeded demonstration dataset, and an unsourced or unverified value is labelled rather than presented as certain."
          />
          <p className="text-xs dim">
            Sourcing and review require a reviewer or administrator account. The backend rejects unverified
            vocabulary, mismatched evidence, and AI-generated text marked as verified; the form is only a
            convenience for authorised users.
          </p>
        </Container>
      </PageSection>
    </>
  );
}
