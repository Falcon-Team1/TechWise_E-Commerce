import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button, ButtonLink } from '../../components/ui';
import { Icon } from '../../components/ui/Icon';
import { useSession } from '../../hooks/useSession';
import { addCartItem, formatMoney, type RankedProduct } from '../../lib/api/techwise';
import { setCartCountFromCart } from './cartStore';
import { useCompare } from './compareStore';
import { ProductImage } from './ProductImage';
import { selectPrimaryImage } from './productImageSelection';
import styles from './shop.module.css';

function stars(average: number | null): string {
  if (average === null) {
    return '';
  }

  const filled = Math.max(0, Math.min(5, Math.round(average)));
  return `${'★'.repeat(filled)}${'☆'.repeat(5 - filled)}`;
}

export function ProductCard({ item }: { item: RankedProduct }) {
  const product = item.product;
  const navigate = useNavigate();
  const { session } = useSession();
  const compare = useCompare();
  const [cartState, setCartState] = useState<'idle' | 'adding' | 'added'>('idle');
  const [notice, setNotice] = useState<string | null>(null);

  const selected = compare.isSelected(product.productId);

  const toggleCompare = () => {
    setNotice(null);

    if (selected) {
      compare.remove(product.productId);
      return;
    }

    const outcome = compare.add({
      productId: product.productId,
      name: product.name,
      brand: product.brand,
      categoryCode: product.categoryCode,
    });

    if (outcome === 'full') {
      setNotice(`You can compare up to ${compare.limit} products. Remove one first.`);
    } else if (outcome === 'category') {
      setNotice('Compare products from the same category only. Clear the current selection first.');
    }
  };

  const addToCart = async () => {
    if (!session) {
      navigate('/sign-in');
      return;
    }

    setCartState('adding');

    try {
      const cart = await addCartItem(product.productId, 1);
      setCartCountFromCart(cart);
      setCartState('added');
    } catch {
      setCartState('idle');
      setNotice('This product could not be added to the cart. Please try again.');
    }
  };

  return (
    <article className={styles.productCard}>
      <div style={{ position: 'relative' }}>
        <ProductImage
          categoryCode={product.categoryCode}
          categoryName={product.categoryName}
          brand={product.brand}
          name={product.name}
          image={selectPrimaryImage(product.images)}
        />
        <button
          type="button"
          className={`${styles.mediaCompare} ${selected ? styles.compareActive : ''}`}
          aria-pressed={selected}
          onClick={toggleCompare}
          title={selected ? 'Remove from comparison' : 'Add to comparison'}
        >
          <Icon name={selected ? 'check' : 'columns'} size={12} />
          {selected ? 'In compare' : 'Compare'}
        </button>
      </div>

      <div className={styles.productBody}>
        <span className={styles.productBrand}>{product.brand}</span>
        <h3 className={styles.productName}>
          <Link to={`/product/${product.productId}`}>{product.name}</Link>
        </h3>
        <span className={styles.productMeta}>{product.categoryName} · {product.modelNumber}</span>

        <div className={styles.ratingRow}>
          {product.reviews.averageRating === null ? (
            <span>No reviews yet</span>
          ) : (
            <>
              <span className={styles.stars} aria-hidden="true">{stars(product.reviews.averageRating)}</span>
              <b>{product.reviews.averageRating.toFixed(1)}</b>
              <span>({product.reviews.count})</span>
            </>
          )}
        </div>

        <ul className={styles.specList}>
          {product.keySpecs.slice(0, 3).map((spec) => (
            <li key={spec.attributeCode} className={styles.specItem}>
              {spec.displayName}: {spec.value ?? '—'}{spec.unit ? ` ${spec.unit}` : ''}
            </li>
          ))}
        </ul>

        <div className={styles.priceRow}>
          <span className={styles.price}>{formatMoney(product.referencePrice, product.currencyCode)}</span>
          <span className={styles.priceNote}>reference</span>
        </div>

        <div className={styles.cardActions}>
          <ButtonLink to={`/product/${product.productId}`} size="sm" variant="secondary">
            View details
          </ButtonLink>
          <Button
            size="sm"
            variant={cartState === 'added' ? 'secondary' : 'primary'}
            loading={cartState === 'adding'}
            onClick={() => void addToCart()}
            iconLeft={cartState === 'added' ? <Icon name="check" size={14} /> : undefined}
          >
            {cartState === 'added' ? 'Added' : 'Add to cart'}
          </Button>
        </div>

        {notice ? <p className={styles.hintText} role="status">{notice}</p> : null}
      </div>
    </article>
  );
}
