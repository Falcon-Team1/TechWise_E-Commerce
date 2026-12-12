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
} from '../components/ui';
import { Chip } from '../features/techwise/components';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { formatMoney, getAsset, getLifecycleAdvice, getTimeline, getUsage } from '../lib/api/techwise';
import { readableLabel, plural } from '../lib/format/labels';

export function AssetPage() {
  const { assetId = '' } = useParams();
  useDocumentTitle('Asset lifecycle');
  const { session } = useSession();
  const enabled = Boolean(session);
  const asset = useApiResource((signal) => getAsset(assetId, signal), { enabled, key: assetId });
  const timeline = useApiResource((signal) => getTimeline(assetId, signal), { enabled, key: assetId });
  const usage = useApiResource((signal) => getUsage(assetId, signal), { enabled, key: assetId });
  const [advice, setAdvice] = useState<Awaited<ReturnType<typeof getLifecycleAdvice>> | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  if (!session) {
    return (
      <Container>
        <EmptyState icon="shield-check" title="Sign in to open an asset" description="Asset detail is owner-only. An administrator may also read it, and the backend decides." action={<ButtonLink to="/sign-in">Sign in</ButtonLink>} />
      </Container>
    );
  }

  if (asset.isLoading) {
    return <Container><LoadingState label="Loading asset…" /></Container>;
  }

  if (asset.error) {
    return (
      <Container>
        <ErrorState error={asset.error} title="This asset is not available to you" onRetry={() => void asset.reload()} />
      </Container>
    );
  }

  if (!asset.data) {
    return <Container><EmptyState title="Asset not found" /></Container>;
  }

  const item = asset.data;

  const advise = async () => {
    setBusy(true);
    setNotice(null);

    try {
      setAdvice(await getLifecycleAdvice(item.productAssetId));
    } catch (error) {
      setNotice(error instanceof Error ? error.message : 'The lifecycle advice could not be computed.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHeader
        eyebrow={`${item.brand} · ${item.modelNumber}`}
        title={item.productName}
        lede={`Owned since ${new Date(item.ownedSince).toLocaleDateString()} · first acquired ${new Date(item.firstAcquiredAt).toLocaleDateString()} · ${plural(item.ownershipPeriodCount, 'ownership period')}`}
        breadcrumbs={[
          { label: 'Home', to: '/home' },
          { label: 'My products', to: '/own' },
          { label: item.productName },
        ]}
        actions={
          <>
            <Button onClick={() => void advise()} loading={busy}>Buy vs upgrade vs resell</Button>
            <ButtonLink to="/sell/manage" variant="secondary">Resell this asset</ButtonLink>
          </>
        }
      />

      <Container>
        {item.hasOpenBlockingCondition ? (
          <p className={styles.note} data-tone="error">
            An active blocking condition or dispute is open on this asset. Listing and transfer are unavailable until it is resolved.
          </p>
        ) : null}

        <div className={styles.twoCol}>
          <div className={styles.stack}>
            <Card>
              <CardHeader kicker="Lifecycle" title="Event timeline" description="Append-only record of what happened to this asset." />
              {timeline.isLoading ? <LoadingState label="Loading timeline…" /> : null}
              {timeline.error ? <ErrorState error={timeline.error} /> : null}
              {timeline.data && timeline.data.length === 0 ? <EmptyState title="No lifecycle events yet" /> : null}
              {timeline.data && timeline.data.length > 0 ? (
                <ol className={styles.timeline}>
                  {timeline.data.map((event, index) => (
                    <li key={`${event.eventType}-${event.occurredAt}-${index}`}>
                      <div className={styles.optionHead}>
                        <span>{event.title}</span>
                        <span className="text-xs dim">{new Date(event.occurredAt).toLocaleString()}</span>
                      </div>
                      {event.detail ? <p className={`text-sm ${event.isMasked ? styles.masked : ''}`}>{event.detail}</p> : null}
                      <Chip>{readableLabel(event.eventType)}</Chip>
                    </li>
                  ))}
                </ol>
              ) : null}
            </Card>

            <Card>
              <CardHeader kicker="Usage" title="Recorded usage" description="Usage belongs to the asset, so it survives a resale." />
              {usage.data && usage.data.length === 0 ? <EmptyState title="No usage recorded" description="Usage records are optional; their absence is not treated as zero." /> : null}
              {usage.data && usage.data.length > 0 ? (
                <ul className={styles.list}>
                  {usage.data.map((entry) => (
                    <li key={entry.usageRecordId} className={styles.optionRow}>
                      <div className={styles.optionHead}>
                        <span>{readableLabel(entry.metricCode)}</span>
                        <span>{entry.value ?? '—'} {entry.unitCode ?? ''}</span>
                      </div>
                      <span className="text-xs dim">{new Date(entry.recordedAt).toLocaleDateString()} {entry.notes ?? ''}</span>
                    </li>
                  ))}
                </ul>
              ) : null}
            </Card>
          </div>

          <aside className={styles.stack}>
            <Card>
              <CardHeader kicker="Condition" title={readableLabel(item.conditionGrade)} description={`Asset status ${readableLabel(item.statusCode)}`} />
              <ul className={styles.list}>
                <li><span className="text-xs dim">Reference price</span><br />{formatMoney(item.referencePrice, item.currencyCode)}</li>
                <li><span className="text-xs dim">Active listing</span><br />{item.activeListingStatus ? readableLabel(item.activeListingStatus) : 'None'}</li>
                <li>
                  <span className="text-xs dim">Seller-reported condition</span><br />
                  {item.conditionClaimGrade ? readableLabel(item.conditionClaimGrade) : 'None recorded'}
                  {item.conditionClaimedAt ? <span className="text-xs dim"> · {new Date(item.conditionClaimedAt).toLocaleDateString()}</span> : null}
                  {item.conditionClaimStatement ? <p className="text-xs">{item.conditionClaimStatement}</p> : null}
                </li>
                <li>
                  <span className="text-xs dim">Platform condition assessment</span><br />
                  {item.conditionAssessedAt ? readableLabel(item.conditionGrade) : 'Not assessed'}
                  {item.conditionAssessedAt ? <span className="text-xs dim"> · {new Date(item.conditionAssessedAt).toLocaleDateString()}</span> : null}
                  {item.conditionAssessmentDetail ? <p className="text-xs">{item.conditionAssessmentDetail}</p> : null}
                </li>
              </ul>
            </Card>

            <Card>
              <CardHeader kicker="Asset identity" title="Instance, origin, and ownership" description="The Product Asset survives resale; these values are not replaced by a new product." />
              <ul className={styles.list}>
                <li>
                  <span className="text-xs dim">Identifier</span><br />
                  <span className={styles.breakText}>{item.identifierType ? `${readableLabel(item.identifierType)} · ${item.identifierValue}` : 'None recorded'}</span>
                </li>
                <li>
                  <span className="text-xs dim">Origin</span><br />
                  {item.originChannel ? readableLabel(item.originChannel) : 'Not recorded'}
                  {item.originPurchasedAt ? ` · purchased ${new Date(item.originPurchasedAt).toLocaleDateString()}` : ''}
                </li>
                <li><span className="text-xs dim">First acquired</span><br />{new Date(item.firstAcquiredAt).toLocaleDateString()}</li>
                <li><span className="text-xs dim">Asset id</span><br /><span className={styles.breakText}>{item.productAssetId}</span></li>
              </ul>
              {item.activeListingId ? (
                <ButtonLink to={`/market/${item.activeListingId}`} size="sm" variant="secondary">Open listing</ButtonLink>
              ) : null}
            </Card>

            <Card>
              <CardHeader kicker="Price records" title="Listing price history" description="Asking prices and recorded historical prices for this asset's listings." />
              {item.priceHistory && item.priceHistory.length > 0 ? (
                <div className={styles.tableWrap}>
                  <table className={styles.table}>
                    <thead>
                      <tr><th scope="col">Type</th><th scope="col">Amount</th><th scope="col">Recorded</th></tr>
                    </thead>
                    <tbody>
                      {item.priceHistory.map((record, index) => (
                        <tr key={`${record.priceTypeCode}-${record.recordedAt}-${index}`}>
                          <td>{readablePriceType(record.priceTypeCode)}</td>
                          <td>{formatMoney(record.amount, record.currencyCode)}</td>
                          <td>{new Date(record.recordedAt).toLocaleDateString()}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              ) : (
                <p className="text-sm dim">No price record is stored for this asset.</p>
              )}
            </Card>

            <Card>
              <CardHeader kicker="Ownership" title="Periods" description="Prior holders are masked unless the period is yours." />
              <ul className={styles.list}>
                {item.ownershipHistory.map((period) => (
                  <li key={`${period.periodStartAt}-${period.holder}`} className={styles.optionRow}>
                    <div className={styles.optionHead}>
                      <span className={period.isRequester ? undefined : styles.masked}>{period.holder}</span>
                      <Badge tone={period.statusCode === 'Active' ? 'success' : 'warning'}>{readableLabel(period.statusCode)}</Badge>
                    </div>
                    <span className="text-xs dim">
                      {new Date(period.periodStartAt).toLocaleDateString()} →{' '}
                      {period.periodEndAt ? new Date(period.periodEndAt).toLocaleDateString() : 'present'}
                    </span>
                  </li>
                ))}
              </ul>
            </Card>

            {advice ? (
              <Card>
                <CardHeader kicker="Recommendation" title={advice.recommendedOption} description={advice.explanation} />
                <div className={styles.stack}>
                  {advice.options.map((option) => (
                    <div key={option.code} className={styles.optionRow}>
                      <div className={styles.optionHead}>
                        <span>{option.title}</span>
                        <b>{(option.score * 100).toFixed(0)}</b>
                      </div>
                      <div className={styles.bar}><span style={{ width: `${Math.max(2, option.score * 100)}%` }} /></div>
                      <ul className={styles.optionReasons}>
                        {option.reasons.map((reason) => <li key={reason}>{reason}</li>)}
                      </ul>
                    </div>
                  ))}
                </div>
                {advice.assumptions.length > 0 ? (
                  <p className="text-xs dim" style={{ marginTop: 10 }}>{advice.assumptions.join(' ')}</p>
                ) : null}
              </Card>
            ) : null}

            {notice ? <p className={styles.note} data-tone="error">{notice}</p> : null}
          </aside>
        </div>
      </Container>

      <PageSection tight>
        <Container>
          <p className="text-xs dim">
            Condition grades come from recorded platform assessments. If none exists, the grade is “Not assessed” — never a fabricated inspection result.
          </p>
        </Container>
      </PageSection>
    </>
  );
}

function readablePriceType(code: string): string {
  switch (code) {
    case 'MarketReference':
      return 'Market reference';
    case 'Historical':
      return 'Historical sale';
    case 'Asking':
      return 'Asking price';
    default:
      return code;
  }
}
