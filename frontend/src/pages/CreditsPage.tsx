import { Container, PageHeader, PageSection } from '../components/ui';
import { useDocumentTitle } from '../hooks/useDocumentTitle';

/**
 * Provenance note for the real catalogue. Product cards never synthesise an image URL: every
 * photograph shown comes from a stored catalogue record, and that record points back here.
 */
export function CreditsPage() {
  useDocumentTitle('Data sources');

  return (
    <>
      <PageHeader
        eyebrow="Data sources"
        title="Where the catalogue comes from"
        lede="TechWise imports product listings from a public retailer catalogue. Every product, specification and photograph keeps the page it was read from."
      />

      <Container>
        <section aria-labelledby="catalogue-source" style={{ marginBottom: 36 }}>
          <h2 id="catalogue-source" style={{ marginBottom: 12 }}>
            Scan Computers (scan.co.uk)
          </h2>

          <ul style={{ display: 'grid', gap: 12, listStyle: 'none', padding: 0, margin: 0 }}>
            <li
              style={{
                display: 'grid',
                gap: 6,
                padding: '14px 16px',
                border: '1px solid var(--border-subtle)',
                borderRadius: 10,
              }}
            >
              <strong>Product identity, specifications, price and photographs</strong>
              <span className="text-sm dim">
                Read from public product pages that the site&apos;s robots.txt allows crawlers to
                fetch. The import keeps the source URL, the retrieval time and the exact published
                specification label on every value.
              </span>
              <span className="text-xs dim">
                Prices are shown in the retailer&apos;s currency (GBP) and are reference prices from
                the listing, not a TechWise quote or an order price.
              </span>
            </li>

            <li
              style={{
                display: 'grid',
                gap: 6,
                padding: '14px 16px',
                border: '1px solid var(--border-subtle)',
                borderRadius: 10,
              }}
            >
              <strong>Verification status</strong>
              <span className="text-sm dim">
                Retailer-published facts are stored as <em>source-attributed</em>, not as verified
                platform facts. A specification is only labelled verified when it has been checked
                against something stronger than a single listing.
              </span>
            </li>

            <li
              style={{
                display: 'grid',
                gap: 6,
                padding: '14px 16px',
                border: '1px solid var(--border-subtle)',
                borderRadius: 10,
              }}
            >
              <strong>Images</strong>
              <span className="text-sm dim">
                Each photograph is the product photograph published on that product&apos;s listing
                page, copied into this build so the catalogue does not hotlink. Trademarks and
                product designs remain the property of their owners; the licence code on each record
                is <code>RetailerListingReference</code>. A product whose listing had no usable
                photograph is not imported, rather than shown with unrelated artwork.
              </span>
            </li>
          </ul>
        </section>
      </Container>

      <PageSection tight>
        <Container>
          <p className="text-xs dim">
            Re-import with <code>python scrapper/master.py</code> followed by{' '}
            <code>python scrapper/normalize_catalogue.py</code>, then{' '}
            <code>dotnet run -- --import-catalogue</code> in the backend.
          </p>
        </Container>
      </PageSection>
    </>
  );
}
