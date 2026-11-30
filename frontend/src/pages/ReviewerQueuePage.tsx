import { Link } from 'react-router-dom';
import {
  Badge,
  ButtonLink,
  Card,
  CardHeader,
  Container,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
  PageSection,
} from '../components/ui';
import { Icon } from '../components/ui/Icon';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { formatMoney, getReviewQueue } from '../lib/api/techwise';
import { readableLabel, plural } from '../lib/format/labels';
import { canReview } from '../lib/auth/roles';

export function ReviewerQueuePage() {
  useDocumentTitle('Reviewer queue');
  const { session } = useSession();
  const allowed = canReview(session?.user.roles);
  const queue = useApiResource((signal) => getReviewQueue(signal), { enabled: allowed });

  return (
    <>
      <PageHeader
        eyebrow="Reviewer · platform assessment"
        title="Reviewer console"
        lede="Listings that need a platform decision. Evidence assessment and eligibility are separate recorded steps; a listing is never made live by a reviewer action alone."
      />

      <Container>
        {!session ? (
          <EmptyState
            icon="shield-check"
            title="Sign in to open the reviewer console"
            description="Reviewer and Administrator roles are granted out of band. The API rejects a non-reviewer token with 403 regardless of this page."
            action={<ButtonLink to="/sign-in" size="sm">Sign in</ButtonLink>}
          />
        ) : null}

        {session && !allowed ? (
          <Card>
            <CardHeader
              kicker="Not authorized"
              title="Reviewer access required"
              description={`Your account has the roles: ${session.user.roles.join(', ') || 'none'}. This page is hidden from customers, and the backend enforces the same rule.`}
            />
            <div className={styles.inlineForm}>
              <ButtonLink to="/own" size="sm" variant="secondary">My products</ButtonLink>
              <ButtonLink to="/market" size="sm" variant="ghost">Marketplace</ButtonLink>
            </div>
          </Card>
        ) : null}

        {allowed ? (
          <div className={styles.stack}>
            {queue.isLoading ? <LoadingState label="Loading review queue…" /> : null}
            {queue.error ? <ErrorState error={queue.error} onRetry={() => void queue.reload()} /> : null}

            {queue.data && queue.data.length === 0 ? (
              <EmptyState
                icon="check-circle"
                title="Nothing needs review"
                description="Listings appear here after a seller submits them, while they are in review, or when they are eligible but not yet published."
              />
            ) : null}

            {queue.data && queue.data.length > 0 ? (
              <Card>
                <CardHeader
                  kicker={`${plural(queue.data.length, 'listing')}`}
                  title="Awaiting platform action"
                  description="Oldest first. Evidence counts include superseded assessments only as assessed rows."
                />
                <div className={styles.tableWrap}>
                  <table className={styles.table}>
                    <thead>
                      <tr>
                        <th scope="col">Listing</th>
                        <th scope="col">Status</th>
                        <th scope="col">Evidence</th>
                        <th scope="col">Assessed</th>
                        <th scope="col">Eligibility</th>
                        <th scope="col">Updated</th>
                        <th scope="col"><span className="sr-only">Open</span></th>
                      </tr>
                    </thead>
                    <tbody>
                      {queue.data.map((item) => (
                        <tr key={item.listing.resaleListingId}>
                          <td>
                            <b>{item.listing.title ?? item.listing.productName}</b>
                            <div className="text-xs dim">
                              {item.listing.brand} · {formatMoney(item.listing.askingPrice, item.listing.currencyCode)}
                            </div>
                          </td>
                          <td>
                            <Badge tone={item.listing.statusCode === 'Eligible' ? 'success' : 'warning'}>
                              {readableLabel(item.listing.statusCode)}
                            </Badge>
                          </td>
                          <td>{item.evidenceCount}</td>
                          <td>{item.assessedCount}</td>
                          <td>{item.latestEligibilityOutcome ?? <span className="text-xs dim">Not assessed</span>}</td>
                          <td className="text-xs">{new Date(item.lastUpdatedAt).toLocaleDateString()}</td>
                          <td>
                            <Link className="text-link" to={`/review/${item.listing.resaleListingId}`}>
                              Review <Icon name="arrow-right" size={13} />
                            </Link>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </Card>
            ) : null}

            <p className="text-xs dim">
              A reviewer decision records an assessment; it does not claim physical inspection, payment, or delivery.
            </p>
          </div>
        ) : null}
      </Container>

      <PageSection tight>
        <Container>
          <p className="text-xs dim">
            Seller reported condition, submitted evidence, platform assessment, and eligibility are distinct records and
            are shown as such on the listing.
          </p>
        </Container>
      </PageSection>
    </>
  );
}
