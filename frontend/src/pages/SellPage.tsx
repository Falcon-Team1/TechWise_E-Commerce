import { useState } from 'react';
import { Link } from 'react-router-dom';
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
import { AuthGate } from '../features/techwise/components';
import { ListingPhotosManager } from '../features/shop/ListingPhotosManager';
import { formatBytes } from '../lib/format/bytes';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { readableLabel } from '../lib/format/labels';
import {
  createListing,
  formatMoney,
  getAsset,
  getMyAssets,
  getMyListings,
  publishListing,
  submitListing,
  uploadEvidenceFile,
} from '../lib/api/techwise';

const evidenceTypes = [
  { code: 'ItemPhoto', label: 'Item photographs' },
  { code: 'SerialPhoto', label: 'Serial number photograph' },
  { code: 'Receipt', label: 'Purchase receipt' },
  { code: 'DevicePhoto', label: 'Device photograph (legacy)' },
  { code: 'ExpiryOrBatch', label: 'Expiry date or batch code' },
  { code: 'EditionOrFormat', label: 'Edition, ISBN, or format' },
  { code: 'DiagnosticReport', label: 'Diagnostic report' },
  { code: 'OwnershipDocument', label: 'Ownership document' },
  { code: 'Other', label: 'Other evidence' },
];

export function SellPage() {
  useDocumentTitle('Sell');
  const { session } = useSession();
  const enabled = Boolean(session);
  const assets = useApiResource((signal) => getMyAssets(signal), { enabled, key: session?.user.userId ?? '' });
  const listings = useApiResource((signal) => getMyListings(signal), { enabled, key: session?.user.userId ?? '' });
  const [assetId, setAssetId] = useState('');
  const [title, setTitle] = useState('');
  const [price, setPrice] = useState('');
  const [description, setDescription] = useState('');
  const [conditionGrade, setConditionGrade] = useState('VeryGood');
  const [conditionStatement, setConditionStatement] = useState('');
  const [identifierType, setIdentifierType] = useState('Serial');
  const [identifierValue, setIdentifierValue] = useState('');
  const [sealCondition, setSealCondition] = useState('NotApplicable');
  const [evidenceType, setEvidenceType] = useState('ItemPhoto');
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [tone, setTone] = useState<'good' | 'warn' | 'error'>('warn');

  const selectedAsset = useApiResource((signal) => getAsset(assetId, signal), {
    enabled: Boolean(assetId),
    key: assetId,
  });

  const refresh = async () => {
    await Promise.all([assets.reload(), listings.reload()]);
  };

  const act = async (work: () => Promise<string>) => {
    setBusy(true);
    setMessage(null);

    try {
      const text = await work();
      setTone('good');
      setMessage(text);
      await refresh();
    } catch (error) {
      setTone('error');
      setMessage(error instanceof Error ? error.message : 'The action failed.');
    } finally {
      setBusy(false);
    }
  };

  const create = () =>
    act(async () => {
      const listing = await createListing({
        productAssetId: assetId,
        title: title.trim(),
        askingPrice: Number(price),
        description: description.trim() || undefined,
        sellerConditionGradeCode: conditionGrade,
        conditionStatement: conditionStatement.trim() || undefined,
        identifierTypeCode: identifierValue.trim() ? identifierType : undefined,
        identifierValue: identifierValue.trim() || undefined,
        sealConditionCode: sealCondition,
      });
      setTitle('');
      setPrice('');
      setDescription('');
      setConditionStatement('');
      setIdentifierValue('');
      return `Draft created for ${listing.productName}. Add the evidence its category requires, then submit it for eligibility review.`;
    });

  return (
    <>
      <PageHeader
        eyebrow="Resell"
        title="Seller workspace"
        lede="A listing is not a sale and not a proof of eligibility. Ownership, platform origin, evidence assessment, and open disputes are all checked before a listing can go live."
      />

      <Container>
        <AuthGate
          signedIn={enabled}
          title="Sign in to sell"
          description="Only the current owner of an asset can create a listing for it. That check runs on the server, against the open ownership period."
        >
          <div className={styles.twoCol}>
            <div className={styles.stack}>
              {listings.isLoading ? <LoadingState label="Loading your listings…" /> : null}
              {listings.error ? <ErrorState error={listings.error} onRetry={() => void listings.reload()} /> : null}
              {listings.data && listings.data.length === 0 ? (
                <EmptyState icon="store" title="No listings yet" description="Create a draft from an asset you own." />
              ) : null}

              {listings.data && listings.data.length > 0 ? (
                <Card>
                  <CardHeader kicker="Your listings" title="Lifecycle" description="Draft → Submitted → In review → Eligible → Live → Sold." />
                  <ul className={styles.list}>
                    {listings.data.map((listing) => (
                      <li key={listing.resaleListingId} className={styles.optionRow}>
                        <div className={styles.optionHead}>
                          <span>
                            {listing.title ?? listing.productName}{' '}
                            <span className="text-xs dim">{formatMoney(listing.askingPrice, listing.currencyCode)}</span>
                          </span>
                          <Badge tone={listing.statusCode === 'Active' ? 'success' : 'warning'}>{readableLabel(listing.statusCode)}</Badge>
                        </div>
                        <div className={styles.inlineForm}>
                          {listing.platformConditionGrade ? (
                            <Badge tone="dark">Platform assessed: {readableGrade(listing.platformConditionGrade)}</Badge>
                          ) : (
                            <Badge tone="neutral">No platform assessment</Badge>
                          )}
                          {listing.eligibilityOutcome ? (
                            <Badge tone={listing.eligibilityOutcome === 'Eligible' ? 'success' : 'warning'}>
                              Eligibility: {readableLabel(listing.eligibilityOutcome)}
                            </Badge>
                          ) : null}
                          {listing.hasAcceptedEvidence ? (
                            <Badge tone="success">Evidence accepted</Badge>
                          ) : (
                            <Badge tone="warning">Evidence pending</Badge>
                          )}
                        </div>
                        <div className={styles.inlineForm}>
                          {listing.statusCode === 'Draft' ? (
                            <Button
                              size="sm"
                              loading={busy}
                              onClick={() => void act(async () => {
                                await submitListing(listing.resaleListingId);
                                return 'Submitted for eligibility review.';
                              })}
                            >
                              Submit for review
                            </Button>
                          ) : null}
                          {listing.statusCode === 'Eligible' ? (
                            <Button
                              size="sm"
                              loading={busy}
                              onClick={() => void act(async () => {
                                await publishListing(listing.resaleListingId);
                                return 'Published to the second-life market.';
                              })}
                            >
                              Publish listing
                            </Button>
                          ) : null}
                          {listing.statusCode === 'Draft' || listing.statusCode === 'Submitted' || listing.statusCode === 'InReview' ? (
                            <>
                              <label className={styles.field} style={{ minWidth: 200 }}>
                                Evidence type
                                <select value={evidenceType} onChange={(event) => setEvidenceType(event.target.value)}>
                                  {evidenceTypes.map((type) => (
                                    <option key={type.code} value={type.code}>{type.label}</option>
                                  ))}
                                </select>
                              </label>
                              <label className={styles.field} style={{ minWidth: 220 }}>
                                Evidence file (PDF, PNG, JPEG · max 5 MB)
                                <input
                                  type="file"
                                  accept="application/pdf,image/png,image/jpeg"
                                  disabled={busy}
                                  onChange={(event) => {
                                    const file = event.target.files?.[0];
                                    event.target.value = '';

                                    if (file) {
                                      void act(async () => {
                                        const evidence = await uploadEvidenceFile(listing.resaleListingId, file, evidenceType);
                                        const sizes = evidence.storedSizeBytes && evidence.originalSizeBytes
                                          ? ` Stored ${formatBytes(evidence.originalSizeBytes)} → ${formatBytes(evidence.storedSizeBytes)}.`
                                          : '';
                                        return `Uploaded ${file.name} as ${readableLabel(evidenceType)}.${sizes} A reviewer must assess it before eligibility can pass.`;
                                      });
                                    }
                                  }}
                                />
                              </label>
                            </>
                          ) : null}
                          <Link className="text-link" to={`/market/${listing.resaleListingId}`}>Open listing</Link>
                        </div>
                        <ListingPhotosManager
                          listingId={listing.resaleListingId}
                          statusCode={listing.statusCode}
                        />
                      </li>
                    ))}
                  </ul>
                </Card>
              ) : null}

              <Card>
                <CardHeader kicker="Eligibility" title="What the platform checks" />
                <ul className={styles.optionReasons}>
                  <li>You are the validated current owner.</li>
                  <li>The asset was originally acquired through the platform.</li>
                  <li>No open blocking condition or dispute.</li>
                  <li>Submitted evidence has been assessed as accepted.</li>
                </ul>
                <p className="text-xs dim">
                  Publishing requires a Reviewer to record an Eligible assessment. Submitting a listing or a file
                  alone never makes it live.
                </p>
              </Card>
            </div>

            <aside className={styles.stack}>
              <Card>
                <CardHeader kicker="New draft" title="List an owned asset" description="Only assets with an open ownership period of your own are accepted. The server re-checks ownership." />
                <div className={styles.stack}>
                  <label className={styles.field}>
                    Asset
                    <select
                      value={assetId}
                      aria-label="Asset"
                      onChange={(event) => setAssetId(event.target.value)}
                    >
                      <option value="">Select an asset…</option>
                      {assets.data?.map((asset) => (
                        <option key={asset.productAssetId} value={asset.productAssetId}>
                          {asset.brand} {asset.productName} · owned since {new Date(asset.ownedSince).toLocaleDateString()}
                        </option>
                      ))}
                    </select>
                  </label>

                  {assetId ? (
                    <div className={styles.optionRow}>
                      <div className={styles.optionHead}>
                        <span className="text-xs">Platform-derived asset record</span>
                        <Badge tone="neutral">Not editable</Badge>
                      </div>
                      {selectedAsset.isLoading ? <LoadingState label="Loading asset record…" /> : null}
                      {selectedAsset.data ? (
                        <ul className={styles.list}>
                          <li><span className="text-xs dim">Origin</span><br />{selectedAsset.data.originChannel ?? 'Not recorded'}{selectedAsset.data.originPurchasedAt ? ` · ${new Date(selectedAsset.data.originPurchasedAt).toLocaleDateString()}` : ''}</li>
                          <li><span className="text-xs dim">Registered identifier</span><br /><span className={styles.breakText}>{selectedAsset.data.identifierType ? `${selectedAsset.data.identifierType} · ${selectedAsset.data.identifierValue}` : 'None recorded'}</span></li>
                          <li><span className="text-xs dim">Platform condition assessment</span><br />{selectedAsset.data.conditionAssessedAt ? `${readableGrade(selectedAsset.data.conditionGrade)} · ${new Date(selectedAsset.data.conditionAssessedAt).toLocaleDateString()}` : 'Not assessed'}</li>
                          <li><span className="text-xs dim">Your previous condition claim</span><br />{selectedAsset.data.conditionClaimGrade ? readableGrade(selectedAsset.data.conditionClaimGrade) : 'None recorded'}</li>
                        </ul>
                      ) : null}
                    </div>
                  ) : null}

                  <label className={styles.field}>
                    Listing title
                    <input value={title} onChange={(event) => setTitle(event.target.value)} maxLength={300} placeholder="e.g. Nexus Pro 16 — 14 months old" />
                  </label>
                  <label className={styles.field}>
                    Asking price ({selectedAsset.data?.currencyCode ?? 'EGP'})
                    <input type="number" min={1} value={price} onChange={(event) => setPrice(event.target.value)} placeholder="42000" />
                  </label>
                  <label className={styles.field}>
                    Condition you report
                    <select value={conditionGrade} onChange={(event) => setConditionGrade(event.target.value)}>
                      <option value="Excellent">Excellent</option>
                      <option value="VeryGood">Very good</option>
                      <option value="Good">Good</option>
                      <option value="Fair">Fair</option>
                      <option value="Poor">Poor</option>
                    </select>
                  </label>
                  <label className={styles.field}>
                    Condition notes (seller-provided)
                    <textarea
                      value={conditionStatement}
                      onChange={(event) => setConditionStatement(event.target.value)}
                      maxLength={2000}
                      rows={3}
                      placeholder="Wear, repairs, accessories included, anything a buyer should know."
                    />
                  </label>
                  <label className={styles.field}>
                    Item seal condition
                    <select value={sealCondition} onChange={(event) => setSealCondition(event.target.value)}>
                      <option value="NotApplicable">Not applicable (durable goods)</option>
                      <option value="Unopened">Unopened / sealed</option>
                      <option value="Opened">Opened / used</option>
                    </select>
                  </label>
                  <p className="text-xs dim">
                    Consumption-sensitive categories (for example beauty) only accept sealed, unopened items. The
                    server refuses anything else instead of reclassifying it.
                  </p>
                  <label className={styles.field}>
                    Product identifier type
                    <select value={identifierType} onChange={(event) => setIdentifierType(event.target.value)}>
                      <option value="Serial">Serial number</option>
                      <option value="IMEI">IMEI</option>
                      <option value="AssetTag">Asset tag</option>
                    </select>
                  </label>
                  <label className={styles.field}>
                    Product identifier value
                    <input
                      value={identifierValue}
                      onChange={(event) => setIdentifierValue(event.target.value)}
                      maxLength={200}
                      placeholder="Printed on the device label"
                    />
                  </label>
                  <label className={styles.field}>
                    Description (optional)
                    <textarea
                      value={description}
                      onChange={(event) => setDescription(event.target.value)}
                      maxLength={2000}
                      rows={3}
                      placeholder="What is included, why you are selling, and how it was used."
                    />
                  </label>
                  <Button onClick={() => void create()} loading={busy} disabled={!assetId || !title.trim() || !price}>
                    Create draft
                  </Button>
                  {message ? <p className={styles.note} data-tone={tone}>{message}</p> : null}
                </div>
              </Card>

              <Card>
                <CardHeader kicker="Honesty" title="What a listing never claims" />
                <ul className={styles.optionReasons}>
                  <li>No physical inspection, unless a platform assessment record exists.</li>
                  <li>No payment, escrow, or shipping is processed.</li>
                  <li>No AI-generated condition grade.</li>
                </ul>
                <div className={styles.inlineForm}>
                  <ButtonLink to="/market" size="sm" variant="secondary">See the market</ButtonLink>
                </div>
              </Card>
            </aside>
          </div>
        </AuthGate>
      </Container>

      <PageSection tight>
        <Container>
          <p className="text-xs dim">
            Evidence files are validated by content signature (PDF, PNG, JPEG), hashed, and stored as
            compressed bytes in the local demo database. Photographs are decoded and re-encoded as JPEG,
            which removes EXIF/GPS metadata; the original and stored sizes are both recorded. Public
            listing photos are selected separately and become visible only when the listing is live.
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
