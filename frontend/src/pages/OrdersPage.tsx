import { Link, useSearchParams } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  Container,
  EmptyState,
  ErrorState,
  LoadingState,
  PageHeader,
  type BadgeTone,
} from '../components/ui';
import { AuthGate } from '../features/techwise/components';
import styles from '../features/techwise/techwise.module.css';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { useSession } from '../hooks/useSession';
import {
  confirmDelivery,
  formatMoney,
  getOrders,
  type CommerceOrder,
} from '../lib/api/techwise';
import { useState } from 'react';

const statusTone: Record<string, BadgeTone> = {
  Paid: 'success',
  Confirmed: 'info',
  PendingPayment: 'warning',
  Cancelled: 'neutral',
  PaymentFailed: 'danger',
};

const statusLabel: Record<string, string> = {
  Paid: 'Paid',
  Confirmed: 'Awaiting delivery',
  PendingPayment: 'Pending payment',
  Cancelled: 'Cancelled',
  PaymentFailed: 'Payment failed',
};

const paymentLabel: Record<string, string> = {
  Online: 'Card (simulated)',
  CashOnDelivery: 'Cash on delivery',
};

function formatDate(value: string): string {
  return new Date(value).toLocaleString(undefined, {
    dateStyle: 'medium',
    timeStyle: 'short',
  });
}

/**
 * Durable order history and receipts. The backend owns every order; this page reads it back
 * after a refresh, so a paid order never disappears with the browser tab.
 */
export function OrdersPage() {
  useDocumentTitle('Orders and receipts');
  const { session } = useSession();
  const [params] = useSearchParams();
  const highlighted = params.get('orderId');
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const orders = useApiResource((signal) => getOrders(signal), {
    enabled: Boolean(session),
    key: session?.user.userId ?? '',
  });

  const confirm = async (order: CommerceOrder) => {
    setBusy(true);
    setMessage(null);

    try {
      const result = await confirmDelivery(order.orderId);
      setMessage(
        result.ownershipCreated
          ? `Delivery confirmed. Ownership for ${result.order.orderReference} was created.`
          : `Delivery confirmed for ${result.order.orderReference}.`,
      );
      await orders.reload();
    } catch (error) {
      setMessage(error instanceof Error ? error.message : 'Delivery could not be confirmed.');
    } finally {
      setBusy(false);
    }
  };

  const sorted = [...(orders.data ?? [])].sort(
    (a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime(),
  );

  return (
    <>
      <PageHeader
        eyebrow="Account"
        title="Orders and receipts"
        lede="Every order recorded for your account, including delivery status and the exact amount charged."
      />

      <Container>
        <AuthGate
          signedIn={Boolean(session)}
          title="Sign in to see your orders"
          description="Order history is stored per account and requires the authenticated buyer."
        >
          {orders.isLoading ? <LoadingState label="Loading orders…" /> : null}
          {orders.error ? <ErrorState error={orders.error} onRetry={() => void orders.reload()} /> : null}
          {message ? <p className={styles.note}>{message}</p> : null}

          {orders.data && sorted.length === 0 ? (
            <EmptyState
              icon="wallet"
              title="No orders yet"
              description="Orders appear here as soon as checkout records one, and stay after a refresh."
              action={
                <Link className="text-link" to="/hardware">
                  Browse the catalogue
                </Link>
              }
            />
          ) : null}

          {sorted.length > 0 ? (
            <div className={styles.stack}>
              {sorted.map((order) => (
                <Card
                  key={order.orderId}
                  id={`order-${order.orderId}`}
                  style={
                    highlighted === order.orderId
                      ? { outline: '2px solid var(--brand-accent, #0d9488)', outlineOffset: 2 }
                      : undefined
                  }
                >
                  <CardHeader
                    kicker={`Order ${order.orderReference}`}
                    title={formatMoney(order.totalAmount, order.currencyCode)}
                    description={`Placed ${formatDate(order.createdAt)} · ${paymentLabel[order.paymentMethodCode] ?? order.paymentMethodCode}`}
                    action={
                      <Badge tone={statusTone[order.statusCode] ?? 'neutral'}>
                        {statusLabel[order.statusCode] ?? order.statusCode}
                      </Badge>
                    }
                  />

                  <dl
                    style={{
                      display: 'grid',
                      gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))',
                      gap: 12,
                      margin: '0 0 16px',
                    }}
                  >
                    <div>
                      <dt className="text-xs dim">Items</dt>
                      <dd style={{ margin: 0, fontWeight: 600 }}>
                        {order.items.reduce((sum, item) => sum + item.quantity, 0)}
                      </dd>
                    </div>
                    <div>
                      <dt className="text-xs dim">Delivery address</dt>
                      <dd style={{ margin: 0 }}>{order.deliveryAddress ?? 'Not provided'}</dd>
                    </div>
                    <div>
                      <dt className="text-xs dim">{order.completedAt ? 'Completed' : 'Status updated'}</dt>
                      <dd style={{ margin: 0 }}>
                        {formatDate(order.completedAt ?? order.createdAt)}
                      </dd>
                    </div>
                  </dl>

                  <table style={{ width: '100%', borderCollapse: 'collapse', marginBottom: 14 }}>
                    <caption className="text-xs dim" style={{ textAlign: 'left', paddingBottom: 6 }}>
                      Receipt lines
                    </caption>
                    <thead>
                      <tr>
                        <th scope="col" style={{ textAlign: 'left', padding: '6px 0', fontSize: '0.72rem' }}>
                          Product
                        </th>
                        <th scope="col" style={{ textAlign: 'right', padding: '6px 0', fontSize: '0.72rem' }}>
                          Qty
                        </th>
                        <th scope="col" style={{ textAlign: 'right', padding: '6px 0', fontSize: '0.72rem' }}>
                          Line total
                        </th>
                      </tr>
                    </thead>
                    <tbody>
                      {order.items.map((item) => (
                        <tr key={item.productId} style={{ borderTop: '1px solid var(--border-subtle)' }}>
                          <td style={{ padding: '8px 0' }}>
                            <Link className="text-link" to={`/product/${item.productId}`}>
                              {item.productName}
                            </Link>
                          </td>
                          <td style={{ padding: '8px 0', textAlign: 'right' }}>{item.quantity}</td>
                          <td style={{ padding: '8px 0', textAlign: 'right' }}>
                            {formatMoney(item.unitPrice * item.quantity, item.currencyCode)}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                    <tfoot>
                      <tr style={{ borderTop: '1px solid var(--border-subtle)' }}>
                        <th scope="row" colSpan={2} style={{ textAlign: 'right', padding: '8px 0' }}>
                          Total
                        </th>
                        <td style={{ padding: '8px 0', textAlign: 'right', fontWeight: 700 }}>
                          {formatMoney(order.totalAmount, order.currencyCode)}
                        </td>
                      </tr>
                    </tfoot>
                  </table>

                  {order.statusCode === 'Confirmed' ? (
                    <Button size="sm" loading={busy} onClick={() => void confirm(order)}>
                      Confirm delivery
                    </Button>
                  ) : null}
                </Card>
              ))}
            </div>
          ) : null}
        </AuthGate>
      </Container>
    </>
  );
}
