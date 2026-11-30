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
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import { readableLabel } from '../lib/format/labels';
import { getMyAssets, getProducts, registerAsset } from '../lib/api/techwise';

export function OwnPage() {
  useDocumentTitle('My products');
  const { session } = useSession();
  const assets = useApiResource((signal) => getMyAssets(signal), { enabled: Boolean(session), key: session?.user.userId ?? '' });
  const catalogue = useApiResource((signal) => getProducts({ page: 1, pageSize: 40 }, signal), { enabled: Boolean(session) });
  const [productId, setProductId] = useState('');
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const register = async () => {
    if (!productId) {
      return;
    }

    setBusy(true);
    setMessage(null);

    try {
      const asset = await registerAsset(productId);
      setMessage(`Registered ${asset.productName}. The asset carries its own identity and first acquisition date.`);
      await assets.reload();
    } catch (error) {
      setMessage(error instanceof Error ? error.message : 'The asset could not be registered.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHeader
        eyebrow="Own"
        title="My products"
        lede="Every owned item is a Product Asset: a physical instance with its own condition, usage, and ownership history. Resale never replaces it."
      />

      <Container>
        <AuthGate
          signedIn={Boolean(session)}
          title="Sign in to see your products"
          description="Sign in to see the products you own, their condition record, and their lifecycle history."
        >
          <div className={styles.twoCol}>
            <div className={styles.stack}>
              {assets.isLoading ? <LoadingState label="Loading your assets…" /> : null}
              {assets.error ? <ErrorState error={assets.error} onRetry={() => void assets.reload()} /> : null}
              {assets.data && assets.data.length === 0 ? (
                <EmptyState icon="box" title="No owned assets yet" description="Register a product you own to start its lifecycle record." />
              ) : null}

              {assets.data && assets.data.length > 0 ? (
                <div className={styles.grid3}>
                  {assets.data.map((asset) => (
                    <Card key={asset.productAssetId}>
                      <CardHeader
                        kicker={`${asset.brand} · ${readableLabel(asset.conditionGrade)}`}
                        title={<Link to={`/own/${asset.productAssetId}`}>{asset.productName}</Link>}
                        description={`Owned since ${new Date(asset.ownedSince).toLocaleDateString()}`}
                        action={asset.activeListingStatus ? <Badge tone="warning">{readableLabel(asset.activeListingStatus)}</Badge> : null}
                      />
                      <p className="text-xs dim">
                        Status: {readableLabel(asset.statusCode)} · first acquired {new Date(asset.firstAcquiredAt).toLocaleDateString()}
                      </p>
                      <div className={styles.inlineForm} style={{ marginTop: 12 }}>
                        <ButtonLink to={`/own/${asset.productAssetId}`} size="sm" variant="secondary">Lifecycle</ButtonLink>
                        <ButtonLink to="/sell/manage" size="sm" variant="ghost">Resell</ButtonLink>
                      </div>
                    </Card>
                  ))}
                </div>
              ) : null}
            </div>

            <aside className={styles.stack}>
              <Card>
                <CardHeader kicker="Register" title="Add an owned product" description="Choose a catalogue product you own. The platform records the asset and opens your ownership period." />
                <div className={styles.stack}>
                  <label className={styles.field}>
                    Product
                    <select value={productId} onChange={(event) => setProductId(event.target.value)}>
                      <option value="">Select a product…</option>
                      {catalogue.data?.items.map((item) => (
                        <option key={item.product.productId} value={item.product.productId}>
                          {item.product.brand} {item.product.name}
                        </option>
                      ))}
                    </select>
                  </label>
                  <Button onClick={() => void register()} loading={busy} disabled={!productId}>Register asset</Button>
                  {message ? <p className={styles.note} data-tone="warn">{message}</p> : null}
                </div>
              </Card>

              <Card>
                <CardHeader kicker="Privacy" title="Prior owners are masked" description="Historical ownership periods are preserved for lifecycle integrity, but another person's identity and personal data are never returned to you." />
              </Card>
            </aside>
          </div>
        </AuthGate>
      </Container>

      <PageSection tight>
        <Container>
          <p className="text-xs dim">
            Registering an asset records ownership. It does not simulate a payment, an order, or a delivery.
          </p>
        </Container>
      </PageSection>
    </>
  );
} //mostafa sharkawy
