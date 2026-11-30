import { useState } from 'react';
import { Button, Card, CardHeader, SelectField, TextField } from '../../components/ui';
import type {
  CheckoutRequest,
  PaymentMethodCode,
} from '../../lib/api/techwise';
import styles from '../techwise/techwise.module.css';

function newIdempotencyKey(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return `co-${crypto.randomUUID()}`;
  }

  return `co-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 12)}`;
}

interface CheckoutFormProps {
  busy: boolean;
  submitLabel?: string;
  description?: string;
  onSubmit: (request: CheckoutRequest) => Promise<void>;
}

/**
 * Shared server-authoritative checkout form for cart and marketplace purchases.
 * The browser sends an idempotency key, payment method, and delivery address. Payment and ownership
 * states are always decided by the backend; there is no client-side payment outcome control.
 */
export function CheckoutForm({
  busy,
  submitLabel = 'Place order',
  description = 'Online payment is simulated by the demonstration payment provider. No card data is collected. Cash on delivery is confirmed after delivery.',
  onSubmit,
}: CheckoutFormProps) {
  const [paymentMethodCode, setPaymentMethodCode] = useState<PaymentMethodCode>('Online');
  const [deliveryAddress, setDeliveryAddress] = useState('');
  const [validationError, setValidationError] = useState<string | null>(null);

  const submit = async () => {
    if (deliveryAddress.trim().length < 10) {
      setValidationError('Enter a delivery address with at least 10 characters.');
      return;
    }

    setValidationError(null);
    await onSubmit({
      idempotencyKey: newIdempotencyKey(),
      paymentMethodCode,
      deliveryAddress: deliveryAddress.trim(),
    });
  };

  return (
    <Card>
      <CardHeader kicker="Secure checkout" title={submitLabel} description={description} />
      <div className={styles.stack}>
        <SelectField
          label="Payment method"
          value={paymentMethodCode}
          onChange={(event) => setPaymentMethodCode(event.target.value as PaymentMethodCode)}
          disabled={busy}
        >
          <option value="Online">Online payment (simulated)</option>
          <option value="CashOnDelivery">Cash on delivery</option>
        </SelectField>
        <TextField
          label="Delivery address"
          value={deliveryAddress}
          onChange={(event) => setDeliveryAddress(event.target.value)}
          placeholder="Street, city, country"
          required
          disabled={busy}
          error={validationError ?? undefined}
        />
        <Button loading={busy} onClick={() => void submit()}>
          {submitLabel}
        </Button>
        <p className="text-xs dim">
          If checkout is retried, it will not create a second order.
        </p>
      </div>
    </Card>
  );
}
