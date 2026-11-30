import { Link } from 'react-router-dom';
import type { ReactNode } from 'react';
import { Badge, Button, ButtonLink, Card, EmptyState, LoadingState, ErrorState } from '../../components/ui';
import { Icon } from '../../components/ui/Icon';
import type { ApiError } from '../../lib/api/errors';
import type { FactProvenance, ProductSummary, RankedProduct, SpecValue } from '../../lib/api/techwise';
import { formatMoney } from '../../lib/api/techwise';
import { ProductImage } from '../shop/ProductImage';
import { selectPrimaryImage } from '../shop/productImageSelection';
import styles from './techwise.module.css';

export function Chip({ children, tone = 'neutral' }: { children: ReactNode; tone?: 'neutral' | 'good' | 'warn' }) {
  return <span className={styles.chip} data-tone={tone}>{children}</span>;
}

export function SpecGrid({ specs }: { specs: SpecValue[] }) {
  if (specs.length === 0) {
    return <p className="text-sm dim">No verified specification values are recorded for this product yet.</p>;
  }

  return (
    <dl className={styles.specGrid}>
      {specs.map((spec) => (
        <div key={spec.attributeCode} className={styles.specRow}>
          <dt>{spec.displayName}</dt>
          <dd>
            {spec.value ?? '—'}
            {spec.unit ? ` ${spec.unit}` : ''}
            {spec.verificationStatus !== 'Verified' ? (
              <span className={styles.specFlag} title={`Verification: ${spec.verificationStatus}`}>
                {spec.verificationStatus}
              </span>
            ) : null}
          </dd>
        </div>
      ))}
    </dl>
  );
}

/** Display labels only; the stored vocabulary code stays in the title attribute. */
function codeLabel(code: string): string {
  return code.replace(/([a-z])([A-Z])/g, '$1 $2');
}

function verificationTone(status: string): 'success' | 'danger' | 'warning' {
  if (status === 'PlatformVerified') {
    return 'success';
  }

  return status === 'Disputed' ? 'danger' : 'warning';
}

export function FactTable({ facts }: { facts: FactProvenance[] }) {
  if (facts.length === 0) {
    return <EmptyState icon="shield-check" title="No provenance records" description="This product has no recorded fact sources." />;
  }

  return (
    <div className={styles.tableWrap}>
      <table className={styles.table}>
        <caption className="sr-only">
          Product facts with producer, verification, confidence, source, evidence, and conflict records
        </caption>
        <thead>
          <tr>
            <th scope="col">Fact</th>
            <th scope="col">Value</th>
            <th scope="col">Produced by</th>
            <th scope="col">Verification</th>
            <th scope="col">Confidence</th>
            <th scope="col">Source and evidence</th>
            <th scope="col">Conflicts</th>
          </tr>
        </thead>
        <tbody>
          {facts.map((fact, index) => (
            <tr key={fact.productFactId || `${fact.factName}-${index}`}>
              <td>{fact.displayName ?? fact.factName}</td>
              <td>{fact.value ?? '—'}</td>
              <td title={fact.producerType}>{codeLabel(fact.producerType)}</td>
              <td>
                <Badge tone={verificationTone(fact.verificationStatus)} title={fact.verificationStatus}>
                  {codeLabel(fact.verificationStatus)}
                </Badge>
                {fact.isDemoData ? <span className={styles.demoFlag}>demo dataset</span> : null}
              </td>
              <td title={fact.confidenceLevel}>{codeLabel(fact.confidenceLevel)}</td>
              <td className="text-xs">
                {fact.isUnsourced ? (
                  <span className={styles.demoFlag}>No source recorded</span>
                ) : (
                  <>
                    <span>{fact.sourceReference ?? fact.sourcePublisher ?? 'Recorded'}</span>
                    {fact.sourcePublisher && fact.sourcePublisher !== fact.sourceReference ? (
                      <span className={styles.demoFlag}> · {fact.sourcePublisher}</span>
                    ) : null}
                  </>
                )}
                {fact.evidence.length > 0 ? (
                  <ul className={styles.reasons}>
                    {fact.evidence.map((item) => (
                      <li key={item.evidenceItemId}>
                        Evidence: {item.fileName} ({codeLabel(item.evidenceTypeCode)}, {codeLabel(item.reviewStatus)})
                      </li>
                    ))}
                  </ul>
                ) : (
                  <span className={styles.demoFlag}> · no linked evidence</span>
                )}
              </td>
              <td className="text-xs">
                {fact.conflicts.length === 0 ? 'None recorded' : (
                  <ul className={styles.reasons}>
                    {fact.conflicts.map((conflict) => (
                      <li key={conflict.informationConflictId}>
                        {codeLabel(conflict.otherFactName)} = {conflict.otherValue ?? '—'}
                        {conflict.otherSourceReference ? ` (${conflict.otherSourceReference})` : ''}
                        {conflict.resolutionStatusCode ? ` · ${codeLabel(conflict.resolutionStatusCode)}` : ''}
                        <span className={styles.demoFlag}> · {conflict.description}</span>
                      </li>
                    ))}
                  </ul>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function ProductCard({ item, showScore = false }: { item: RankedProduct; showScore?: boolean }) {
  const product: ProductSummary = item.product;

  return (
    <Card className={styles.productCard}>
      <div className={styles.cardMedia}>
        <ProductImage
          categoryCode={product.categoryCode}
          categoryName={product.categoryName}
          brand={product.brand}
          name={product.name}
          image={selectPrimaryImage(product.images)}
        />
      </div>

      <div className={styles.productHead}>
        <div>
          <div className={styles.productBrand}>{product.brand}</div>
          <h3 className={styles.productName}>
            <Link to={`/product/${product.productId}`}>{product.name}</Link>
          </h3>
          <div className={styles.productMeta}>{product.categoryName} · {product.modelNumber}</div>
        </div>
        {showScore ? (
          <div className={styles.score} title="Deterministic match score computed by the backend">
            <b>{Math.round(item.matchScore * 100)}</b>
            <span>match</span>
          </div>
        ) : null}
      </div>

      <ul className={styles.specChips}>
        {product.keySpecs.slice(0, 4).map((spec) => (
          <li key={spec.attributeCode}>
            <Chip>{spec.displayName}: {spec.value ?? '—'}{spec.unit ? ` ${spec.unit}` : ''}</Chip>
          </li>
        ))}
      </ul>

      {showScore && item.matchReasons.length > 0 ? (
        <ul className={styles.reasons}>
          {item.matchReasons.slice(0, 3).map((reason) => (
            <li key={reason}>
              <Icon name="check-circle" size={13} /> {reason}
            </li>
          ))}
        </ul>
      ) : null}

      <div className={styles.productFoot}>
        <div className={styles.price}>
          {formatMoney(product.referencePrice, product.currencyCode)}
          <span className="text-xs dim"> reference price</span>
        </div>
        <div className={styles.productActions}>
          <ButtonLink to={`/product/${product.productId}`} size="sm" variant="secondary">
            Details
          </ButtonLink>
          <ButtonLink to={`/compare?ids=${product.productId}`} size="sm" variant="ghost">
            Compare
          </ButtonLink>
        </div>
      </div>
    </Card>
  );
}

export function ResourceState<T>({
  status,
  error,
  data,
  isLoading,
  onRetry,
  emptyTitle,
  emptyDescription,
  children,
  loadingLabel = 'Loading…',
}: {
  status: string;
  error: ApiError | null;
  data: T | null;
  isLoading: boolean;
  onRetry?: () => void;
  emptyTitle?: string;
  emptyDescription?: string;
  children: (data: T) => ReactNode;
  loadingLabel?: string;
}) {
  if (isLoading || status === 'loading') {
    if (status === 'loading' && data === null) {
      return <LoadingState label={loadingLabel} />;
    }
  }

  if (error) {
    return <ErrorState error={error} onRetry={onRetry} />;
  }

  if (data === null) {
    return emptyTitle ? (
      <EmptyState title={emptyTitle} description={emptyDescription} />
    ) : (
      <LoadingState label={loadingLabel} />
    );
  }

  return <>{children(data)}</>;
}

export function AuthGate({
  title,
  description,
  children,
  signedIn,
}: {
  title: string;
  description: string;
  children: ReactNode;
  signedIn: boolean;
}) {
  if (signedIn) {
    return <>{children}</>;
  }

  return (
    <Card className={styles.gate}>
      <div className={styles.gateIcon}>
        <Icon name="shield-check" size={22} />
      </div>
      <h3>{title}</h3>
      <p className="text-sm dim">{description}</p>
      <div className={styles.gateActions}>
        <ButtonLink to="/sign-in?mode=signin" size="sm">Sign in</ButtonLink>
        <ButtonLink to="/sign-in?mode=register" size="sm" variant="secondary">Create an account</ButtonLink>
      </div>
      <p className={styles.gateFoot}>
        Permissions are checked for every request, so this page only shows what your account is
        allowed to see.
      </p>
    </Card>
  );
}

export function ActionNote({ tone, children }: { tone: 'good' | 'warn' | 'error'; children: ReactNode }) {
  return <p className={styles.note} data-tone={tone}>{children}</p>;
}

export function RetryButton({ onClick }: { onClick: () => void }) {
  return (
    <Button variant="secondary" size="sm" iconLeft={<Icon name="refresh" size={14} />} onClick={onClick}>
      Retry
    </Button>
  );
}
