import { Link } from 'react-router-dom';
import { formatMoney, type DiscoveryCard as DiscoveryCardModel } from '../../lib/api/techwise';
import { ProductImage } from './ProductImage';
import { selectPrimaryImage } from './productImageSelection';
import styles from './shop.module.css';

/**
 * One recommendation in the one-submission discovery view. The `Best For` line is request-specific
 * copy supplied by the backend, and the reasons are the recorded facts behind it. A trade-off is
 * shown only when the backend had evidence for both sides of the comparison.
 */
export function DiscoveryCard({ card }: { card: DiscoveryCardModel }) {
  return (
    <article className={`${styles.productCard} ${styles.discoveryCard}`}>
      <div className={styles.discoveryMedia}>
        <ProductImage
          categoryCode={card.categoryCode}
          categoryName={card.categoryCode.replace(/_/g, ' ')}
          brand={card.brand}
          name={card.name}
          image={selectPrimaryImage(card.images)}
        />
      </div>

      <div className={styles.productBody}>
        <span className={styles.bestForLabel}>Best For</span>
        <span className={styles.bestFor}>{card.bestFor}</span>
        <span className={styles.productBrand}>{card.brand}</span>
        <h3 className={styles.productName}>
          <Link to={`/product/${card.productId}`}>{card.name}</Link>
        </h3>

        <ul className={styles.reasonList}>
          {card.reasons.map((reason) => (
            <li key={`${reason.label}-${reason.detail}`}>
              <b>{reason.label}:</b> {reason.detail}
            </li>
          ))}
        </ul>

        {card.tradeOff ? <p className={styles.tradeOff}>{card.tradeOff}</p> : null}

        <div className={styles.priceRow}>
          <span className={styles.price}>{formatMoney(card.price, card.currencyCode)}</span>
          <span className={styles.priceNote}>observed offer</span>
        </div>

        <Link className={styles.discoveryLink} to={`/product/${card.productId}`}>
          View details
        </Link>
      </div>
    </article>
  );
}
