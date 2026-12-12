import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import {
  Button,
  ButtonLink,
  Card,
  CardHeader,
  Container,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
} from '../components/ui';
import { Icon } from '../components/ui/Icon';
import { AuthGate } from '../features/techwise/components';
import { CheckoutForm } from '../features/shop/CheckoutForm';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import {
  checkout,
  confirmDelivery,
  formatMoney,
  getCart,
  getOrders,
  removeCartItem,
  updateCartItem,
  type CheckoutRequest,
  type CheckoutResult,
  type CommerceCartItem,
  type CommerceOrder,
} from '../lib/api/techwise';

function statusMessage(result: CheckoutResult): string {
  if (result.order.statusCode === 'Paid') {
    return `Order ${result.order.orderReference} is paid${result.ownershipCreated ? ' and ownership was created' : ''}.`;
  }

  if (result.order.statusCode === 'Confirmed') {
    return `Order ${result.order.orderReference} is confirmed. Ownership is created when delivery is confirmed.`;
  }

  if (result.order.statusCode === 'Cancelled') {
    return `Order ${result.order.orderReference} was cancelled. No ownership was created.`;
  }

  return `Order ${result.order.orderReference} was not paid. No ownership was created.`;
}

/** Database-owned catalogue photograph with the same honest no-photo fallback as the catalogue. */
function CartThumb({ item }: { item: CommerceCartItem }) {
  const [failed, setFailed] = useState(false);

  if (item.imageUrl && !failed) {
    return (
      <span className={styles.cartMedia}>
        <img
          src={item.imageUrl}
          alt={item.productName}
          loading="lazy"
          decoding="async"
          onError={() => setFailed(true)}
        />
      </span>
    );
  }

  return (
    <span className={`${styles.cartMedia} ${styles.cartMediaEmpty}`} role="img" aria-label={`${item.productName} — no product photograph`}>
      <span className={styles.cartNoPhotoMark} aria-hidden="true">
        {(item.brandName || item.productName).slice(0, 2).toUpperCase()}
      </span>
      <small>No photograph</small>
    </span>
  );
}

export function CartPage() {
  useDocumentTitle('Cart');
  const navigate = useNavigate();
  const { session } = useSession();
  const cart = useApiResource((signal) => getCart(signal), {
    enabled: Boolean(session),
    key: session?.user.userId ?? '',
  });
  const orders = useApiResource((signal) => getOrders(signal), {
    enabled: Boolean(session),
    key: session?.user.userId ?? '',
  });
  const [busy, setBusy] = useState(false);
  const [pendingLine, setPendingLine] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [lastResult, setLastResult] = useState<CheckoutResult | null>(null);

  const remove = async (productId: string) => {
    setBusy(true);
    setPendingLine(productId);
    try {
      await removeCartItem(productId);
      await cart.reload();
    } finally {
      setPendingLine(null);
      setBusy(false);
    }
  };

  const setQuantity = async (item: CommerceCartItem, quantity: number) => {
    if (quantity < 1 || quantity > 20 || quantity === item.quantity) {
      return;
    }

    setPendingLine(item.productId);
    try {
      await updateCartItem(item.productId, quantity);
      await cart.reload();
    } finally {
      setPendingLine(null);
    }
  };

  const placeOrder = async (request: CheckoutRequest) => {
    setBusy(true);
    setMessage(null);
    setLastResult(null);
    try {
      const result = await checkout(request);
      setLastResult(result);
      setMessage(statusMessage(result));
      await Promise.all([cart.reload(), orders.reload()]);
    } catch (error) {
      setMessage(error instanceof Error ? error.message : 'Checkout could not be completed.');
    } finally {
      setBusy(false);
    }
  };

  const completeDelivery = async (order: CommerceOrder) => {
    setBusy(true);
    setMessage(null);
    try {
      const result = await confirmDelivery(order.orderId);
      setLastResult(result);
      setMessage(statusMessage(result));
      await orders.reload();
    } catch (error) {
      setMessage(error instanceof Error ? error.message : 'Delivery could not be confirmed.');
    } finally {
      setBusy(false);
    }
  };

  const pendingCod = orders.data?.filter((order) => order.statusCode === 'Confirmed') ?? [];
  const itemCount = cart.data?.items.reduce((total, item) => total + item.quantity, 0) ?? 0;

  return (
    <>
      <PageHeader
        eyebrow="Purchase"
        title="Cart"
        lede="Review the products you selected. The order is confirmed only after payment or delivery, and ownership is created at that point."
      />
      <Container>
        <AuthGate
          signedIn={Boolean(session)}
          title="Sign in to use your cart"
          description="Cart and checkout require the authenticated buyer."
        >
          {cart.isLoading ? <LoadingState label="Loading cart…" /> : null}
          {cart.error ? <ErrorState error={cart.error} onRetry={() => void cart.reload()} /> : null}
          {cart.data && cart.data.items.length === 0 ? (
            <EmptyState
              icon="cart"
              title="Your cart is empty"
              description="Add a product from the catalogue, or browse the second-life market for an owned asset with a recorded history."
              action={
                <div className={styles.cartEmptyActions}>
                  <Button onClick={() => navigate('/hardware')}>Browse the catalogue</Button>
                  <ButtonLink to="/market" variant="secondary">Second-life market</ButtonLink>
                </div>
              }
            />
          ) : null}
          {cart.data && cart.data.items.length > 0 ? (
            <div className={styles.cartLayout}>
              <section className={styles.cartItems} aria-label="Cart items">
                <div className={styles.cartItemsHead}>
                  <h2>{itemCount} {itemCount === 1 ? 'item' : 'items'}</h2>
                  <Link className="text-link" to="/hardware">Continue shopping</Link>
                </div>

                <ul className={styles.cartList}>
                  {cart.data.items.map((item) => {
                    const lineTotal = item.unitPrice * item.quantity;
                    const pending = pendingLine === item.productId;
                    const atMin = item.quantity <= 1;
                    const atMax = item.quantity >= 20;

                    return (
                      <li key={item.productId} className={styles.cartItem}>
                        <Link to={`/product/${item.productId}`} className={styles.cartMediaLink} aria-label={`View ${item.productName}`}>
                          <CartThumb item={item} />
                        </Link>

                        <div className={styles.cartInfo}>
                          <span className={styles.cartBrand}>
                            {[item.brandName, item.categoryName].filter(Boolean).join(' · ') || 'Catalogue product'}
                          </span>
                          <Link to={`/product/${item.productId}`} className={styles.cartName}>
                            {item.productName}
                          </Link>
                          <span className={styles.cartUnit}>
                            {formatMoney(item.unitPrice, item.currencyCode)} each
                          </span>
                          {item.supplierName ? (
                            <span className={styles.cartUnit}>Sold by {item.supplierName}</span>
                          ) : null}
                        </div>

                        <div className={styles.cartControls}>
                          <div className={styles.qtyControl} role="group" aria-label={`Quantity for ${item.productName}`}>
                            <button
                              type="button"
                              className={styles.qtyButton}
                              onClick={() => void setQuantity(item, item.quantity - 1)}
                              disabled={pending || busy || atMin}
                              aria-label={`Decrease quantity of ${item.productName}`}
                            >
                              <Icon name="minus" size={14} />
                            </button>
                            <span className={styles.qtyValue} aria-live="polite">{item.quantity}</span>
                            <button
                              type="button"
                              className={styles.qtyButton}
                              onClick={() => void setQuantity(item, item.quantity + 1)}
                              disabled={pending || busy || atMax}
                              aria-label={`Increase quantity of ${item.productName}`}
                            >
                              <Icon name="plus" size={14} />
                            </button>
                          </div>
                          <button
                            type="button"
                            className={styles.cartRemove}
                            onClick={() => void remove(item.productId)}
                            disabled={pending || busy}
                          >
                            <Icon name="trash" size={14} /> Remove
                          </button>
                        </div>

                        <div className={styles.cartLineTotal}>
                          <span>Line total</span>
                          <b>{formatMoney(lineTotal, item.currencyCode)}</b>
                        </div>
                      </li>
                    );
                  })}
                </ul>

                {pendingCod.length > 0 ? (
                  <Card>
                    <CardHeader
                      kicker="Cash on delivery"
                      title={`${pendingCod.length} order${pendingCod.length === 1 ? '' : 's'} awaiting delivery`}
                      description="Ownership is created only when delivery is confirmed."
                    />
                    <div className={styles.cartCodActions}>
                      {pendingCod.map((order) => (
                        <Button
                          key={order.orderId}
                          size="sm"
                          variant="secondary"
                          loading={busy}
                          onClick={() => void completeDelivery(order)}
                        >
                          Confirm delivery for {order.orderReference.slice(0, 8)}
                        </Button>
                      ))}
                    </div>
                  </Card>
                ) : null}
              </section>

              <aside className={styles.cartAside} aria-label="Order summary and checkout">
                <div className={styles.cartSummary}>
                  <h2>Order summary</h2>
                  <dl className={styles.summaryRows}>
                    <div>
                      <dt>Items</dt>
                      <dd>{itemCount}</dd>
                    </div>
                    <div>
                      <dt>Subtotal</dt>
                      <dd>{formatMoney(cart.data.totalAmount, cart.data.currencyCode)}</dd>
                    </div>
                    <div>
                      <dt>Delivery</dt>
                      <dd>Confirmed at checkout</dd>
                    </div>
                  </dl>
                  <div className={styles.summaryTotal}>
                    <span>Total</span>
                    <b>{formatMoney(cart.data.totalAmount, cart.data.currencyCode)}</b>
                  </div>
                  <p className={styles.summaryNote}>
                    Totals are confirmed when the order is placed. Retrying checkout cannot create a second order.
                  </p>
                  <p className="text-xs dim">
                    <Link className="text-link" to="/orders">Orders and receipts</Link>
                  </p>
                </div>

                <CheckoutForm busy={busy} onSubmit={placeOrder} />

                {message ? <p className={styles.note} role="status">{message}</p> : null}
                {lastResult ? (
                  <p className={styles.note}>
                    <Link className="text-link" to={`/orders?orderId=${lastResult.order.orderId}`}>
                      Open the receipt for {lastResult.order.orderReference}
                    </Link>
                  </p>
                ) : null}
                {lastResult?.requiresDeliveryConfirmation ? (
                  <Button
                    loading={busy}
                    onClick={() => {
                      if (lastResult) {
                        void completeDelivery(lastResult.order);
                      }
                    }}
                  >
                    Confirm delivery now
                  </Button>
                ) : null}
              </aside>
            </div>
          ) : null}
          {message && cart.data?.items.length === 0 ? <p className={styles.note}>{message}</p> : null}
        </AuthGate>
      </Container>
    </>
  );
}
