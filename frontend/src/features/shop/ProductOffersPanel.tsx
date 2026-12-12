import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Badge, Button, Card, CardHeader, ErrorState, LoadingState } from '../../components/ui';
import { Icon } from '../../components/ui/Icon';
import { useApiResource } from '../../hooks/useApiResource';
import { useSession } from '../../hooks/useSession';
import {
  addCartItem,
  formatMoney,
  getProductOfferComparison,
  getProductOffers,
  type ProductOfferView,
} from '../../lib/api/techwise';
import shop from './shop.module.css';

function formatDate(value: string): string {
  return new Date(value).toLocaleDateString(undefined, {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
  });
}

function conditionLabel(code: string): string {
  return code === 'Unknown' ? 'Condition not stated' : code;
}

function availabilityLabel(code: string): string {
  switch (code) {
    case 'Available':
      return 'Available';
    case 'Unavailable':
      return 'Not available';
    default:
      return 'Availability not stated';
  }
}

function shippingLabel(offer: ProductOfferView): string {
  return offer.shippingAmount === null
    ? 'Shipping not recorded'
    : `${formatMoney(offer.shippingAmount, offer.currencyCode)} shipping recorded`;
}

/**
 * Supplier offers and the Best-deal comparison. The reference offer is selected by the backend;
 * only offers from other suppliers, for the same variant, condition, and currency, below the
 * reference price are shown. A retailer link stays an external visit.
 */
export function ProductOffersPanel({ productId }: { productId: string }) {
  const navigate = useNavigate();
  const { session } = useSession();
  const offers = useApiResource((signal) => getProductOffers(productId, signal), { key: productId });
  const comparison = useApiResource((signal) => getProductOfferComparison(productId, undefined, signal), {
    key: productId,
  });
  const [busyOffer, setBusyOffer] = useState<string | null>(null);
  const [note, setNote] = useState<string | null>(null);

  const addInternalOffer = async (offer: ProductOfferView) => {
    if (!session) {
      navigate('/sign-in');
      return;
    }

    setBusyOffer(offer.productOfferId);
    setNote(null);

    try {
      await addCartItem(offer.productId, 1, offer.productOfferId);
      navigate('/cart');
    } catch (error) {
      setNote(error instanceof Error ? error.message : 'This offer could not be added to the cart.');
    } finally {
      setBusyOffer(null);
    }
  };

  if (offers.isLoading || comparison.isLoading) {
    return (
      <Card>
        <CardHeader kicker="Suppliers" title="Comparing recorded offers" />
        <LoadingState label="Loading supplier offers…" />
      </Card>
    );
  }

  if (offers.error || comparison.error) {
    return (
      <Card>
        <CardHeader kicker="Suppliers" title="Supplier offers could not be loaded" />
        <ErrorState
          error={offers.error ?? comparison.error!}
          onRetry={() => {
            void offers.reload();
            void comparison.reload();
          }}
        />
      </Card>
    );
  }

  if (!offers.data || offers.data.length === 0) {
    return (
      <Card>
        <CardHeader
          kicker="Suppliers"
          title="No supplier offer recorded"
          description="A comparison appears only when an observed offer for this exact variant has been stored. Nothing is inferred from the reference price."
        />
      </Card>
    );
  }

  const result = comparison.data;
  const reference = result?.referenceOffer ?? null;

  return (
    <Card>
      <CardHeader
        kicker="Suppliers"
        title={reference ? `Reference offer · ${reference.supplier.displayName}` : 'Supplier offers'}
        description="A reference price is one observed offer, not a TechWise stock quote. Comparisons use the recorded native price and currency."
      />

      {reference ? (
        <div className={shop.offerReference}>
          <div className={shop.offerHead}>
            <div>
              <p className={shop.offerPrice}>{formatMoney(reference.nativePrice, reference.currencyCode)}</p>
              <p className={shop.offerMeta}>
                {conditionLabel(reference.conditionCode)} · {availabilityLabel(reference.availabilityCode)} ·{' '}
                observed {formatDate(reference.observedAt)}
              </p>
            </div>
            <Badge tone="neutral">Reference offer</Badge>
          </div>
          <p className={shop.offerMeta}>{shippingLabel(reference)}</p>
          <OfferAction
            offer={reference}
            busy={busyOffer === reference.productOfferId}
            onAdd={() => void addInternalOffer(reference)}
          />
        </div>
      ) : null}

      {result && result.qualifyingOffers.length > 0 ? (
        <>
          <p className={shop.offerSubhead}>Best deal from another supplier</p>
          <ul className={shop.offerList}>
            {result.qualifyingOffers.map((offer) => (
              <li key={offer.productOfferId} className={shop.offerRow}>
                <div className={shop.offerHead}>
                  <div>
                    <p className={shop.offerSupplier}>{offer.supplier.displayName}</p>
                    <p className={shop.offerPrice}>{formatMoney(offer.nativePrice, offer.currencyCode)}</p>
                  </div>
                  {reference ? (
                    <Badge tone="success">
                      Save {formatMoney(reference.nativePrice - offer.nativePrice, offer.currencyCode)}
                    </Badge>
                  ) : null}
                </div>
                <p className={shop.offerMeta}>
                  {conditionLabel(offer.conditionCode)} · {availabilityLabel(offer.availabilityCode)} ·{' '}
                  observed {formatDate(offer.observedAt)}
                </p>
                <p className={shop.offerMeta}>{shippingLabel(offer)}</p>
                <OfferAction
                  offer={offer}
                  busy={busyOffer === offer.productOfferId}
                  onAdd={() => void addInternalOffer(offer)}
                />
              </li>
            ))}
          </ul>
        </>
      ) : (
        <p className={shop.offerEmpty}>{result?.emptyReason ?? 'No cheaper matching offer is recorded.'}</p>
      )}

      <p className={shop.offerRule}>{result?.shippingBasis ?? 'Item price before shipping.'}</p>
      <p className={shop.offerRule}>{result?.rule}</p>
      {note ? <p className={shop.errorText} role="status">{note}</p> : null}
    </Card>
  );
}

function OfferAction({
  offer,
  busy,
  onAdd,
}: {
  offer: ProductOfferView;
  busy: boolean;
  onAdd: () => void;
}) {
  if (offer.isPurchasableInternally) {
    return (
      <Button
        variant="secondary"
        loading={busy}
        onClick={onAdd}
        iconLeft={<Icon name="wallet" size={15} />}
      >
        Buy this offer
      </Button>
    );
  }

  return (
    <a
      className="text-link"
      href={offer.sourceUrl}
      target="_blank"
      rel="noreferrer noopener"
      aria-label={`View offer at ${offer.supplier.displayName} in a new tab`}
    >
      View offer at {offer.supplier.displayName} <Icon name="arrow-right" size={13} />
    </a>
  );
}
