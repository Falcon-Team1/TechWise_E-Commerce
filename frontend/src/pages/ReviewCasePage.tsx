import { useState } from 'react';
import { useParams } from 'react-router-dom';
import {
  Badge,
  Button,
  ButtonLink,
  Card,
  CardHeader,
  Container,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
  PageSection,
  SectionHeader,
} from '../components/ui';
import { Icon } from '../components/ui/Icon';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import {
  assessEvidence,
  assessListingCondition,
  downloadEvidenceFile,
  formatMoney,
  getListing,
  raiseBlockingCondition,
  resolveBlockingCondition,
  runEligibility,
  type AssessmentOutcome,
} from '../lib/api/techwise';
import { canReview } from '../lib/auth/roles';
import { readableLabel, plural } from '../lib/format/labels';

const outcomes = ['Accepted', 'Rejected', 'Insufficient', 'PartiallyAccepted'];

export function ReviewCasePage() {
  const { listingId = '' } = useParams();
  useDocumentTitle('Review listing');
  const { session } = useSession();
  const allowed = canReview(session?.user.roles);
  const listing = useApiResource((signal) => getListing(listingId, signal), { key: listingId, enabled: allowed });

  const [busy, setBusy] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [tone, setTone] = useState<'good' | 'warn' | 'error'>('warn');
  const [eligibility, setEligibility] = useState<AssessmentOutcome | null>(null);
  const [grade, setGrade] = useState('VeryGood');
  const [gradeDetail, setGradeDetail] = useState('');
  const [blockType, setBlockType] = useState('Dispute');
  const [blockDescription, setBlockDescription] = useState('');

  const run = async (key: string, work: () => Promise<string>) => {
    setBusy(key);
    setMessage(null);

    try {
      const text = await work();
      setTone('good');
      setMessage(text);
      await listing.reload();
    } catch (error) {
      setTone('error');
      setMessage(error instanceof Error ? error.message : 'The action failed.');
    } finally {
      setBusy(null);
    }
  };

  if (!session) {
    return (
      <Container>
        <EmptyState
          icon="shield-check"
          title="Sign in to review"
          description="Reviewer and Administrator roles are required. The backend enforces this on every reviewer endpoint."
          action={<ButtonLink to="/sign-in" size="sm">Sign in</ButtonLink>}
        />
      </Container>
    );
  }

  if (!allowed) {
    return (
      <Container>
        <EmptyState
          icon="shield-check"
          title="Reviewer access required"
          description={`Your account has the roles: ${session.user.roles.join(', ') || 'none'}. This page is not part of the customer application.`}
          action={<ButtonLink to="/market" size="sm" variant="secondary">Back to the market</ButtonLink>}
        />
      </Container>
    );
  }

  if (listing.isLoading) {
    return <Container><LoadingState label="Loading the review case…" /></Container>;
  }

  if (listing.error) {
    return (
      <Container>
        <ErrorState error={listing.error} title="This review case could not be loaded" onRetry={() => void listing.reload()} />
      </Container>
    );
  }

  if (!listing.data) {
    return <Container><EmptyState title="Listing not found" /></Container>;
  }

  const item = listing.data;
  const sellerReported = item.sellerConditionGrade;
  const platformAssessed = item.platformConditionGrade;

  return (
    <>
      <PageHeader
        eyebrow={`Reviewer · ${readableLabel(item.statusCode)}`}
        title={item.title ?? item.productName}
        lede={`${item.brand} · asking ${formatMoney(item.askingPrice, item.currencyCode)} · submitted ${new Date(item.createdAt).toLocaleDateString()}`}
        actions={<ButtonLink to="/review" variant="secondary">Back to queue</ButtonLink>}
      />

      <Container>
        {message ? <p className={styles.note} data-tone={tone}>{message}</p> : null}

        <div className={styles.twoCol}>
          <div className={styles.stack}>
            <Card>
              <CardHeader
                kicker="Trust tiers"
                title="What is claimed, submitted, and assessed"
                description="These records are never merged. Reviewing evidence does not establish eligibility by itself."
              />
              <div className={styles.tableWrap}>
                <table className={styles.table}>
                  <thead>
                    <tr><th scope="col">Tier</th><th scope="col">Value</th><th scope="col">Source</th></tr>
                  </thead>
                  <tbody>
                    <tr>
                      <td>Seller reported condition</td>
                      <td>{sellerReported}</td>
                      <td className="text-xs">Seller claim</td>
                    </tr>
                    <tr>
                      <td>Evidence</td>
                      <td>{plural(item.evidence.length, 'submission')}</td>
                      <td className="text-xs">Uploaded files</td>
                    </tr>
                    <tr>
                      <td>Platform condition assessment</td>
                      <td>{platformAssessed ?? <span className="text-xs dim">No assessment recorded</span>}</td>
                      <td className="text-xs">Platform assessment</td>
                    </tr>
                    <tr>
                      <td>Eligibility result</td>
                      <td>{item.eligibilityOutcome ?? <span className="text-xs dim">Not assessed</span>}</td>
                      <td className="text-xs">Deterministic eligibility</td>
                    </tr>
                  </tbody>
                </table>
              </div>
              <p className="text-xs dim" style={{ marginTop: 10 }}>
                Platform confidence reflects the recorded assessment only. No physical inspection is claimed or implied.
              </p>
            </Card>

            <Card>
              <CardHeader
                kicker="Step 0"
                title="Category requirements"
                description="Derived from the product category's declared capabilities. Mandatory evidence blocks eligibility; optional items are advisory."
              />
              <div className={styles.inlineForm}>
                <Badge tone={item.resaleAllowed === false ? 'warning' : 'success'}>
                  {item.resaleAllowed === false ? 'Resale not supported' : 'Resale supported'}
                </Badge>
                {item.requiresSealedItem ? <Badge tone="warning">Sealed item required</Badge> : null}
                {item.sealConditionCode ? <Badge tone="neutral">Seal: {readableLabel(item.sealConditionCode)}</Badge> : null}
                <Badge tone="dark">{readableLabel(item.categoryCode || 'uncategorised')}</Badge>
              </div>
              {item.categoryEvidenceChecklist && item.categoryEvidenceChecklist.length > 0 ? (
                <ul className={styles.optionReasons}>
                  {item.categoryEvidenceChecklist.map((entry) => (
                    <li key={entry.evidenceTypeCode}>
                      <Badge tone={entry.isSatisfied ? 'success' : entry.isMandatory ? 'warning' : 'neutral'}>
                        {entry.isSatisfied ? 'Satisfied' : entry.isMandatory ? 'Required' : 'Optional'}
                      </Badge>{' '}
                      {entry.label}
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="text-xs dim">No category-specific evidence checklist applies to this listing.</p>
              )}
            </Card>

            <Card>
              <CardHeader
                kicker="Step 1"
                title="Evidence submissions"
                description="Open the stored file, then record an outcome. A new decision supersedes the previous one without deleting it."
              />
              {item.evidence.length === 0 ? (
                <EmptyState icon="shield-check" title="No evidence submitted" description="Ask the seller to upload evidence before eligibility can pass." />
              ) : null}

              {item.evidence.map((submission) => (
                <div key={submission.evidenceSubmissionId} className={styles.optionRow}>
                  <div className={styles.optionHead}>
                    <span>
                      {submission.purposeCode} · {submission.itemTypes.join(', ')}
                    </span>
                    <Badge tone={submission.assessmentOutcome === 'Accepted' ? 'success' : 'warning'}>
                      {submission.assessmentOutcome ? readableLabel(submission.assessmentOutcome) : submission.reviewStatusCode ? readableLabel(submission.reviewStatusCode) : 'Pending'}
                    </Badge>
                  </div>
                  <span className="text-xs dim">Submitted {new Date(submission.submittedAt).toLocaleString()}</span>
                  {submission.assessmentDetail ? <p className="text-xs">{submission.assessmentDetail}</p> : null}

                  <div className={styles.inlineForm} style={{ marginTop: 8 }}>
                    <Button
                      size="sm"
                      variant="secondary"
                      iconLeft={<Icon name="external-link" size={14} />}
                      loading={busy === `file-${submission.evidenceSubmissionId}`}
                      onClick={() => void run(`file-${submission.evidenceSubmissionId}`, async () => {
                        const itemId = submission.itemIds?.[0];

                        if (!itemId) {
                          throw new Error('This submission has no stored file to open.');
                        }

                        const blob = await downloadEvidenceFile(listingId, itemId);
                        const url = URL.createObjectURL(blob);
                        window.open(url, '_blank', 'noopener');
                        return 'The stored evidence file was opened from the protected endpoint.';
                      })}
                    >
                      Open file
                    </Button>

                    {outcomes.map((outcome) => (
                      <Button
                        key={outcome}
                        size="sm"
                        variant={outcome === 'Accepted' ? 'primary' : 'ghost'}
                        loading={busy === `${submission.evidenceSubmissionId}-${outcome}`}
                        onClick={() => void run(`${submission.evidenceSubmissionId}-${outcome}`, async () => {
                          await assessEvidence(listingId, submission.evidenceSubmissionId, outcome);
                          return `Recorded ${outcome} for this submission.`;
                        })}
                      >
                        {outcome}
                      </Button>
                    ))}
                  </div>
                </div>
              ))}
            </Card>

            <Card>
              <CardHeader
                kicker="Step 2"
                title="Platform condition assessment"
                description="Recorded from the submitted listing and evidence. This is a platform assessment, not a physical inspection and not the seller's claim."
              />
              <div className={styles.stack}>
                <label className={styles.field}>
                  Assessed grade
                  <select value={grade} onChange={(event) => setGrade(event.target.value)}>
                    <option value="Excellent">Excellent</option>
                    <option value="VeryGood">Very good</option>
                    <option value="Good">Good</option>
                    <option value="Fair">Fair</option>
                    <option value="Poor">Poor</option>
                  </select>
                </label>
                <label className={styles.field}>
                  Assessment detail
                  <textarea
                    value={gradeDetail}
                    onChange={(event) => setGradeDetail(event.target.value)}
                    rows={2}
                    maxLength={2000}
                    placeholder="What the evidence supports, and what it does not establish."
                  />
                </label>
                <Button
                  loading={busy === 'condition'}
                  onClick={() => void run('condition', async () => {
                    const result = await assessListingCondition(listingId, grade, gradeDetail.trim() || undefined);
                    setGradeDetail('');
                    return `Platform condition assessment recorded: ${readableLabel(result.gradeCode)}. Previous assessment superseded, not deleted.`;
                  })}
                >
                  Record platform assessment
                </Button>
              </div>
            </Card>

            <Card>
              <CardHeader
                kicker="Step 3"
                title="Eligibility assessment"
                description="Runs the deterministic check: validated current owner, platform origin, no open blocking condition, and accepted evidence."
              />
              <Button
                loading={busy === 'eligibility'}
                onClick={() => void run('eligibility', async () => {
                  const result = await runEligibility(listingId);
                  setEligibility(result);
                  return `Eligibility outcome: ${result.outcome}.`;
                })}
              >
                Run eligibility assessment
              </Button>

              {eligibility ? (
                <div className={styles.stack} style={{ marginTop: 12 }}>
                  <Badge tone={eligibility.outcome === 'Eligible' ? 'success' : 'warning'}>{eligibility.outcome}</Badge>
                  <p className="text-sm">{eligibility.detail}</p>
                  {eligibility.satisfiedRequirements.length > 0 ? (
                    <ul className={styles.optionReasons}>
                      {eligibility.satisfiedRequirements.map((reason) => (
                        <li key={reason}>Satisfied — {reason}</li>
                      ))}
                    </ul>
                  ) : null}
                  {eligibility.unmetRequirements.length > 0 ? (
                    <ul className={styles.optionReasons}>
                      {eligibility.unmetRequirements.map((reason) => (
                        <li key={reason}>Not yet — {reason}</li>
                      ))}
                    </ul>
                  ) : null}
                </div>
              ) : null}
            </Card>

            <Card>
              <CardHeader
                kicker="Step 4"
                title="Blocking conditions"
                description="Raise a dispute, ownership mismatch, condition, or policy block. An open block prevents eligibility and transfer."
              />
              <div className={styles.stack}>
                <label className={styles.field}>
                  Condition type
                  <select value={blockType} onChange={(event) => setBlockType(event.target.value)}>
                    <option value="Dispute">Dispute</option>
                    <option value="OwnershipMismatch">Ownership mismatch</option>
                    <option value="Condition">Condition</option>
                    <option value="Policy">Policy</option>
                  </select>
                </label>
                <label className={styles.field}>
                  Description
                  <textarea
                    value={blockDescription}
                    onChange={(event) => setBlockDescription(event.target.value)}
                    rows={2}
                    maxLength={1000}
                    placeholder="What is blocked, and what would resolve it?"
                  />
                </label>
                <Button
                  variant="danger"
                  loading={busy === 'block'}
                  disabled={blockDescription.trim().length < 5}
                  onClick={() => void run('block', async () => {
                    const result = await raiseBlockingCondition(listingId, blockType, blockDescription.trim());
                    setBlockDescription('');
                    return `Blocking condition recorded: ${result.conditionTypeCode}.`;
                  })}
                >
                  Raise blocking condition
                </Button>

                {item.blockingConditions && item.blockingConditions.length > 0 ? (
                  <ul className={styles.list}>
                    {item.blockingConditions.map((condition) => (
                      <li key={condition.blockingConditionId} className={styles.optionRow}>
                        <div className={styles.optionHead}>
                          <span>{condition.conditionTypeCode}</span>
                          <Badge tone={condition.resolvedAt ? 'neutral' : condition.isBlocking ? 'danger' : 'warning'}>
                            {condition.resolvedAt ? 'Resolved' : condition.isBlocking ? 'Blocking' : 'Cleared'}
                          </Badge>
                        </div>
                        <p className={styles.breakText}>{condition.description}</p>
                        <span className="text-xs dim">Raised {new Date(condition.raisedAt).toLocaleString()}</span>
                        {!condition.resolvedAt ? (
                          <Button
                            size="sm"
                            variant="secondary"
                            loading={busy === condition.blockingConditionId}
                            onClick={() => void run(condition.blockingConditionId, async () => {
                              await resolveBlockingCondition(condition.blockingConditionId);
                              return 'Blocking condition resolved. The asset stays blocked while another open condition exists.';
                            })}
                          >
                            Resolve
                          </Button>
                        ) : null}
                      </li>
                    ))}
                  </ul>
                ) : (
                  <p className="text-sm dim">No blocking condition is recorded for this asset.</p>
                )}
              </div>
            </Card>
          </div>

          <aside className={styles.stack}>
            <Card>
              <CardHeader kicker="Listing" title={item.productName} description={`Asset ${item.productAssetId}`} />
              <ul className={styles.list}>
                <li><span className="text-xs dim">Seller</span><br />{item.sellerDisplayName}</li>
                <li><span className="text-xs dim">Status</span><br />{readableLabel(item.statusCode)}</li>
                <li><span className="text-xs dim">Published</span><br />{item.publishedAt ? new Date(item.publishedAt).toLocaleDateString() : 'Not published'}</li>
              </ul>
              <div className={styles.inlineForm} style={{ marginTop: 10 }}>
                <ButtonLink to={`/market/${item.resaleListingId}`} size="sm" variant="secondary">Buyer view</ButtonLink>
              </div>
            </Card>

            <Card>
              <CardHeader kicker="Lifecycle" title="State history" />
              <ol className={styles.timeline}>
                {item.statusHistory.map((change, index) => (
                  <li key={`${change.to}-${change.occurredAt}-${index}`}>
                    <div className={styles.optionHead}>
                      <span>{change.from} → {change.to}</span>
                      <span className="text-xs dim">{new Date(change.occurredAt).toLocaleDateString()}</span>
                    </div>
                    {change.reason ? <p className="text-xs dim">{change.reason}</p> : null}
                  </li>
                ))}
              </ol>
            </Card>
          </aside>
        </div>
      </Container>

      <PageSection tight>
        <Container>
          <SectionHeader
            kicker="Boundary"
            title="What a reviewer cannot do"
            description="A reviewer decision does not transfer ownership, take payment, publish a listing, or edit the submitted file. Publication remains the seller's action after an Eligible outcome."
          />
        </Container>
      </PageSection>
    </>
  );
}
