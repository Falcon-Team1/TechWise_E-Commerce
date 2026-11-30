import { Link } from 'react-router-dom';
import {
  Badge,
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
import { ProductImage } from '../features/shop/ProductImage';
import { selectPrimaryImage } from '../features/shop/productImageSelection';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { formatMoney, getMarketListings } from '../lib/api/techwise';
import { readableLabel } from '../lib/format/labels';

export function MarketPage() {
  useDocumentTitle('Second-life market');
  const listings = useApiResource((signal) => getMarketListings(signal));

  return (
    <>
      <PageHeader
        eyebrow="Second life · eligibility-checked"
        title="Second-life marketplace"
        lede="Only listings whose platform eligibility assessment passed are shown here. Seller claims, submitted evidence, and platform assessment stay separate — no listing is described as physically inspected."
      />

      <Container>
        {listings.isLoading ? <LoadingState label="Loading listings…" /> : null}
        {listings.error ? <ErrorState error={listings.error} onRetry={() => void listings.reload()} /> : null}

        {listings.data && listings.data.length === 0 ? (
          <EmptyState
            icon="store"
            title="No listing is live right now"
            description="A listing becomes visible only after the owner submits it, the platform finds it eligible, and the owner publishes it."
          />
        ) : null}

        {listings.data && listings.data.length > 0 ? (
          <>
            <SectionHeader kicker={`${listings.data.length} live listing${listings.data.length === 1 ? '' : 's'}`} title="Available assets" description="The product asset, not a new product, changes hands." />
            <div className={styles.grid3}>
              {listings.data.map((listing) => (
                <Card key={listing.resaleListingId}>
                  <ProductImage
                    categoryCode={listing.categoryCode ?? 'catalogue'}
                    brand={listing.brand}
                    name={listing.productName}
                    image={selectPrimaryImage(listing.images)}
                  />
                  <CardHeader
                    kicker={`${listing.brand} · ${readableGrade(listing.sellerConditionGrade)} reported by seller`}
                    title={<Link to={`/market/${listing.resaleListingId}`}>{listing.title ?? listing.productName}</Link>}
                    description={listing.productName}
                    action={<Badge tone={listing.statusCode === 'Reserved' ? 'warning' : 'success'}>{readableLabel(listing.statusCode)}</Badge>}
                  />
                  <div className={styles.inlineForm} style={{ marginBottom: 10 }}>
                    {listing.platformConditionGrade ? (
                      <Badge tone="dark">Platform assessed: {readableGrade(listing.platformConditionGrade)}</Badge>
                    ) : (
                      <Badge tone="neutral">No platform assessment</Badge>
                    )}
                    {listing.hasAcceptedEvidence ? (
                      <Badge tone="success">Evidence accepted</Badge>
                    ) : (
                      <Badge tone="warning">Evidence pending</Badge>
                    )}
                    {listing.eligibilityOutcome ? (
                      <Badge tone={listing.eligibilityOutcome === 'Eligible' ? 'success' : 'warning'}>
                        {readableLabel(listing.eligibilityOutcome)}
                      </Badge>
                    ) : null}
                  </div>
                  <div className={styles.productFoot}>
                    <div className={styles.price}>{formatMoney(listing.askingPrice, listing.currencyCode)}</div>
                    <span className="text-xs dim">
                      {listing.publishedAt ? `Published ${new Date(listing.publishedAt).toLocaleDateString()}` : 'Not published'}
                    </span>
                  </div>
                </Card>
              ))}
            </div>
          </>
        ) : null}
      </Container>

      <PageSection tight>
        <Container>
          <p className="text-xs dim">
            A completed checkout and transfer closes the seller's ownership period and opens a new one for the buyer.
            The asset's first acquisition date and usage history are unchanged. Payments are simulated by the configured
            test provider; no real card processing occurs.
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
