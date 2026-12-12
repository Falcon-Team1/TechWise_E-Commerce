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
import {
  checkoutListing,
  confirmDelivery,
  formatMoney,
  getListing,
  transferListing,
  updateListingPrice,
  uploadEvidenceFile,
  type CheckoutRequest,
  type CheckoutResult,
  type TransferResult,
} from '../lib/api/techwise';
import { CheckoutForm } from '../features/shop/CheckoutForm';
import { ProductImage } from '../features/shop/ProductImage';
import { ListingPhotoThumb } from '../features/shop/ListingPhotoThumb';
import shopStyles from '../features/shop/shop.module.css';
import { selectPrimaryImage } from '../features/shop/productImageSelection';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { readableLabel } from '../lib/format/labels';

export function ListingPage() {
  const { listingId = '' } = useParams();
  useDocumentTitle('Listing');
  const { session } = useSession();
  const listing = useApiResource((signal) => getListing(listingId, signal), { key: listingId });
  const [order, setOrder] = useState<CheckoutResult | null>(null);
  const [transfer, setTransfer] = useState<TransferResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [sellerBusy, setSellerBusy] = useState(false);
  const [sellerNote, setSellerNote] = useState<string | null>(null);
  const [priceDraft, setPriceDraft] = useState('');

  const completeTransfer = async (purchaseOrderId: string) => {
    const result = await transferListing(listingId, purchaseOrderId);
    setTransfer(result);
    // The listing stops being public once the transfer completes, so a reload can
    // legitimately 404 for the new owner. The success state below stays authoritative.
    await listing.reload().catch(() => undefined);
  };

  const purchase = async (request: CheckoutRequest) => {
    setBusy(true);
    setError(null);

    try {
      const result = await checkoutListing(listingId, request);
      setOrder(result);
      if (result.order.statusCode === 'Paid') {
        await completeTransfer(result.order.orderId);
      }
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'The purchase could not be completed.');
    } finally {
      setBusy(false);
    }
  };

  const confirm = async () => {
    if (!order) {
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const result = await confirmDelivery(order.order.orderId);
      setOrder(result);
      await completeTransfer(result.order.orderId);
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Delivery could not be confirmed.');
    } finally {
      setBusy(false);
    }
  };

  const reprice = async () => {
    const amount = Number(priceDraft);

    if (!Number.isFinite(amount) || amount <= 0) {
      setSellerNote('Enter an asking price greater than zero.');
      return;
    }

    setSellerBusy(true);
    setSellerNote(null);

    try {
      await updateListingPrice(listingId, amount);
      await listing.reload();
      setSellerNote(`Asking price updated to ${formatMoney(amount)}. The previous price stays in the price history.`);
      setPriceDraft('');
    } catch (caught) {
      setSellerNote(caught instanceof Error ? caught.message : 'The price could not be updated.');
    } finally {
      setSellerBusy(false);
    }
  };

  const upload = async (file: File) => {
    setSellerBusy(true);
    setSellerNote(null);

    try {
      await uploadEvidenceFile(listingId, file);
      await listing.reload();
      setSellerNote(`${file.name} was uploaded. A reviewer must assess it before eligibility can pass.`);
    } catch (caught) {
      setSellerNote(caught instanceof Error ? caught.message : 'The evidence could not be uploaded.');
    } finally {
      setSellerBusy(false);
    }
  };

  if (listing.isLoading) {
    return <Container><LoadingState label="Loading listing…" /></Container>;
  }

  if (transfer) {
    return (
      <Container>
        <Card>
          <CardHeader kicker="Ownership transfer" title="This product is now yours" />
          <p className={styles.note} data-tone="good">{transfer.notice}</p>
          <p className={styles.note}>
            The listing is no longer public. The asset keeps its identity and history in My products.
          </p>
          <ButtonLink to="/own">View my products</ButtonLink>
        </Card>
      </Container>
    );
  }

  if (listing.error) {
    return (
      <Container>
        <ErrorState
          error={listing.error}
          title="This listing is not available"
          description={listing.error.status === 404 ? 'The listing is not published and does not belong to you.' : undefined}
          onRetry={() => void listing.reload()}
        />
      </Container>
    );
  }

  if (!listing.data) {
    return <Container><EmptyState title="Listing not found" /></Container>;
  }

  const item = listing.data;
  const sellerClaim = item.sellerConditionGrade;
  const platformClaim = item.platformConditionGrade;

  return (
    <>
      <PageHeader
        eyebrow={`${item.brand} · ${readableLabel(item.statusCode)}`}
        title={item.title ?? item.productName}
        lede={item.description ?? 'The seller did not provide a description.'}
        breadcrumbs={[
          { label: 'Home', to: '/home' },
          { label: 'Marketplace', to: '/market' },
          { label: item.title ?? item.productName },
        ]}
        actions={
          <>
            <ButtonLink to={`/product/${item.productId}`} variant="secondary">Product facts</ButtonLink>
            {item.isPurchasable && !item.isOwnedByRequester && !order ? (
              <Badge tone="neutral">Purchase below to claim this listing</Badge>
            ) : null}
          </>
        }
      />

      <Container>
        {error ? <p className={styles.note} data-tone="error">{error}</p> : null}
        {!session ? (
          <p className={styles.note} data-tone="warn">
            Sign in to take ownership. A transfer cannot be completed anonymously, or to the
            current owner.
          </p>
        ) : null}

        <div className={styles.twoCol}>
          <div className={styles.stack}>
            <ProductImage
              categoryCode={item.categoryCode ?? 'catalogue'}
              brand={item.brand}
              name={item.productName}
              image={selectPrimaryImage(item.images)}
              className={styles.listingMedia}
              showProvenance
            />
            {item.photos && item.photos.length > 0 ? (
              <Card>
                <CardHeader
                  kicker="Seller photos"
                  title="Selected by the seller"
                  description="These photos become visible to everyone only after the listing passes eligibility review and is published. They are separate from private evidence."
                />
                <ul className={shopStyles.photoGrid}>
                  {item.photos.map((photo) => (
                    <li key={photo.listingPhotoId} className={shopStyles.photoCell}>
                      <ListingPhotoThumb
                        listingId={item.resaleListingId}
                        photo={photo}
                        alt={`Seller photo ${photo.displayOrder + 1} of ${item.productName}`}
                      />
                      <span className={shopStyles.photoMeta}>
                        {photo.pixelWidth} × {photo.pixelHeight}
                      </span>
                    </li>
                  ))}
                </ul>
              </Card>
            ) : null}
            <Card>
              <CardHeader kicker="Trust tiers" title="What is claimed, submitted, and assessed" description="These classes are never merged into one badge. The three records below come from different tables." />
              <div className={styles.tableWrap}>
                <table className={styles.table}>
                  <thead>
                    <tr><th scope="col">Tier</th><th scope="col">Recorded value</th></tr>
                  </thead>
                  <tbody>
                    <tr>
                      <td>Seller reported</td>
                      <td>
                        {readableGrade(sellerClaim)}
                        {item.sellerConditionClaimedAt ? (
                          <span className="text-xs dim"> · {new Date(item.sellerConditionClaimedAt).toLocaleDateString()}</span>
                        ) : null}
                        {item.sellerConditionStatement ? (
                          <p className="text-xs">{item.sellerConditionStatement}</p>
                        ) : (
                          <p className="text-xs dim">No seller statement recorded.</p>
                        )}
                      </td>
                    </tr>
                    <tr>
                      <td>Evidence submitted</td>
                      <td>
                        {item.evidence.length} submission{item.evidence.length === 1 ? '' : 's'}
                        {item.evidence.some((submission) => submission.assessmentOutcome === 'Accepted')
                          ? <span className="text-xs dim"> · at least one accepted</span>
                          : <span className="text-xs dim"> · none accepted yet</span>}
                      </td>
                    </tr>
                    <tr>
                      <td>Platform assessed</td>
                      <td>
                        {platformClaim ? readableGrade(platformClaim) : <span className="text-xs dim">No assessment recorded</span>}
                        {item.platformConditionAssessedAt ? (
                          <span className="text-xs dim"> · {new Date(item.platformConditionAssessedAt).toLocaleDateString()}</span>
                        ) : null}
                        {item.platformConditionDetail ? <p className="text-xs">{item.platformConditionDetail}</p> : null}
                      </td>
                    </tr>
                    <tr>
                      <td>Eligibility outcome</td>
                      <td>
                        {item.eligibilityOutcome ? readableLabel(item.eligibilityOutcome) : <span className="text-xs dim">Not assessed</span>}
                        {item.eligibilityDetail ? <p className="text-xs">{item.eligibilityDetail}</p> : null}
                        <p className="text-xs dim">
                          Ownership basis {(item.eligibilityOwnershipBasisCount ?? 0)} · Evidence basis{' '}
                          {(item.eligibilityEvidenceBasisCount ?? 0)}
                          {item.eligibilityConditionGrade ? ` · Condition basis ${readableGrade(item.eligibilityConditionGrade)}` : ''}
                        </p>
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </Card>

            <Card>
              <CardHeader kicker="Evidence" title={`${item.evidence.length} submission${item.evidence.length === 1 ? '' : 's'}`} description="Uploaded evidence is recorded with its assessment. A file name is not proof of authenticity." />
              {item.evidence.length === 0 ? <EmptyState icon="shield-check" title="No evidence submitted" /> : null}
              {item.evidence.length > 0 ? (
                <ul className={styles.list}>
                  {item.evidence.map((submission) => (
                    <li key={submission.evidenceSubmissionId} className={styles.optionRow}>
                      <div className={styles.optionHead}>
                        <span>{submission.purposeCode}</span>
                        <Badge tone={submission.assessmentOutcome === 'Accepted' ? 'success' : 'warning'}>
                          {submission.assessmentOutcome ? readableLabel(submission.assessmentOutcome) : submission.reviewStatusCode ? readableLabel(submission.reviewStatusCode) : 'Pending'}
                        </Badge>
                      </div>
                      <span className="text-xs dim">
                        {submission.itemTypes.join(', ')} · submitted {new Date(submission.submittedAt).toLocaleDateString()}
                      </span>
                      {submission.assessmentDetail ? <p className="text-xs">{submission.assessmentDetail}</p> : null}
                    </li>
                  ))}
                </ul>
              ) : null}
            </Card>

            <Card>
              <CardHeader kicker="History" title="Listing state changes" />
              <ul className={styles.timeline}>
                {item.statusHistory.map((change, index) => (
                  <li key={`${change.to}-${change.occurredAt}-${index}`}>
                    <div className={styles.optionHead}>
                      <span>{change.from} → {change.to}</span>
                      <span className="text-xs dim">{new Date(change.occurredAt).toLocaleString()}</span>
                    </div>
                    {change.reason ? <p className="text-xs dim">{change.reason}</p> : null}
                  </li>
                ))}
              </ul>
            </Card>

            <Card>
              <CardHeader
                kicker="Price records"
                title="Price history"
                description="Asking prices recorded by the seller and historical second-life prices are separate record types."
              />
              {item.priceHistory && item.priceHistory.length > 0 ? (
                <div className={styles.tableWrap}>
                  <table className={styles.table}>
                    <thead>
                      <tr><th scope="col">Type</th><th scope="col">Amount</th><th scope="col">Recorded</th><th scope="col">Source</th></tr>
                    </thead>
                    <tbody>
                      {item.priceHistory.map((record, index) => (
                        <tr key={`${record.priceTypeCode}-${record.recordedAt}-${index}`}>
                          <td>{readablePriceType(record.priceTypeCode)}</td>
                          <td>{formatMoney(record.amount, record.currencyCode)}</td>
                          <td>{new Date(record.recordedAt).toLocaleDateString()}</td>
                          <td className={styles.breakText}>{record.sourceReference ?? '—'}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              ) : (
                <p className="text-sm dim">No price record is stored for this listing.</p>
              )}
            </Card>

            <Card>
              <CardHeader
                kicker="Asset, not a new product"
                title="What changes hands"
                description="The listing points at one physical product asset. Ownership periods change; the asset and the product model stay."
              />
              <ul className={styles.list}>
                <li>
                  <span className="text-xs dim">Asset identifier</span><br />
                  <span className={styles.breakText}>
                    {item.assetLifecycle?.identifierType ?? 'Identifier'} ·{' '}
                    {item.assetLifecycle?.identifierMasked ?? 'not recorded'}
                  </span>
                </li>
                <li>
                  <span className="text-xs dim">First acquired</span><br />
                  {item.assetLifecycle ? new Date(item.assetLifecycle.firstAcquiredAt).toLocaleDateString() : '—'}
                </li>
                <li>
                  <span className="text-xs dim">Origin</span><br />
                  {item.assetLifecycle?.originChannel ?? 'not recorded'}
                  {item.assetLifecycle?.originPurchasedAt
                    ? ` · ${new Date(item.assetLifecycle.originPurchasedAt).toLocaleDateString()}`
                    : ''}
                </li>
                <li>
                  <span className="text-xs dim">Ownership periods</span><br />
                  {item.assetLifecycle?.ownershipPeriodCount ?? 0} recorded
                </li>
              </ul>
              <p className="text-xs dim">Previous owners' names and contact details are never returned on this page.</p>
            </Card>
          </div>

          <aside className={styles.stack}>
            <Card>
              <CardHeader kicker="Asking price" title={formatMoney(item.askingPrice, item.currencyCode)} description="The asking price is a seller record. It is not a valuation." />
              <ul className={styles.list}>
                <li><span className="text-xs dim">Seller</span><br />{item.sellerDisplayName}</li>
                <li><span className="text-xs dim">Asset</span><br /><span className={styles.breakText}>{item.productAssetId}</span></li>
                <li><span className="text-xs dim">Published</span><br />{item.publishedAt ? new Date(item.publishedAt).toLocaleDateString() : '—'}</li>
              </ul>
            </Card>

            {item.hasOpenBlockingCondition ? (
              <p className={styles.note} data-tone="error">
                An active blocking condition is recorded against this asset. Listing publication and ownership
                transfer are refused until a reviewer resolves it.
              </p>
            ) : null}

            {item.isOwnedByRequester ? (
              <Card>
                <CardHeader
                  kicker="Seller tools"
                  title="Reprice or add evidence"
                  description="Only the current owner can use these controls. Both actions are re-checked on the server."
                />
                <div className={styles.stack}>
                  <label className={styles.field}>
                    New asking price ({item.currencyCode})
                    <input
                      type="number"
                      min={1}
                      value={priceDraft}
                      onChange={(event) => setPriceDraft(event.target.value)}
                      placeholder={String(item.askingPrice)}
                    />
                  </label>
                  <Button
                    size="sm"
                    variant="secondary"
                    loading={sellerBusy}
                    disabled={!priceDraft}
                    onClick={() => void reprice()}
                  >
                    Update asking price
                  </Button>
                  <label className={styles.field}>
                    Upload evidence (PDF, PNG, JPEG · max 5 MB)
                    <input
                      type="file"
                      accept="application/pdf,image/png,image/jpeg"
                      disabled={sellerBusy}
                      onChange={(event) => {
                        const file = event.target.files?.[0];
                        event.target.value = '';
                        if (file) {
                          void upload(file);
                        }
                      }}
                    />
                  </label>
                  {sellerNote ? <p className={styles.note} data-tone="warn">{sellerNote}</p> : null}
                </div>
              </Card>
            ) : null}

            {item.isPurchasable && !item.isOwnedByRequester && !transfer ? (
              <CheckoutForm
                busy={busy}
                submitLabel="Buy this product"
                description="This purchase uses the same order and payment process as a catalogue order. Ownership transfers only after a paid order."
                onSubmit={purchase}
              />
            ) : null}
            {order?.requiresDeliveryConfirmation ? (
              <Card>
                <CardHeader
                  kicker="Cash on delivery"
                  title="Confirm delivery to claim ownership"
                  description={`Order ${order.order.orderReference} is confirmed. The backend creates ownership and transfers the listing only after confirmation.`}
                />
                <Button loading={busy} onClick={() => void confirm()}>Confirm delivery and claim</Button>
              </Card>
            ) : null}
            {order && !order.requiresDeliveryConfirmation && !transfer ? (
              <p className={styles.note}>Order {order.order.orderReference}: {readableLabel(order.order.statusCode)}.</p>
            ) : null}

            <Card>
              <CardHeader kicker="Ownership transfer" title="What completing this does" />
              <ul className={styles.optionReasons}>
                <li>Closes the seller's ownership period.</li>
                <li>Opens a new period for the buyer.</li>
                <li>Keeps the asset identity, first acquisition date, usage, and history.</li>
                <li>Payment is recorded on the order; no escrow is claimed.</li>
              </ul>
            </Card>
          </aside>
        </div>
      </Container>

      <PageSection tight>
        <Container>
          <p className="text-xs dim">
            No physical inspection is claimed anywhere on this page. Platform confidence reflects the recorded
            assessment only.
          </p>
        </Container>
      </PageSection>
    </>
  );
}

function readableGrade(code: string): string {
  switch (code) {
    case 'VeryGood':
      return 'Very good';
    case 'NotAssessed':
      return 'Not assessed';
    default:
      return code;
  }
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
