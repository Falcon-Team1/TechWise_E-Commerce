import { useSyncExternalStore } from 'react';
import type { CommerceCart } from '../../lib/api/techwise';

/**
 * Display-only cart count.
 *
 * The backend owns the cart. This store caches the quantity total returned by the cart API so the
 * header can show a stable badge without inventing a client-side cart. It resets on sign-out and is
 * refreshed by the header after navigation away from cart/checkout.
 */

const CHANGE_EVENT = 'techwise:cart-count-changed';
let count = 0;

function subscribe(listener: () => void): () => void {
  if (typeof window === 'undefined') {
    return () => undefined;
  }

  window.addEventListener(CHANGE_EVENT, listener);
  return () => window.removeEventListener(CHANGE_EVENT, listener);
}

function getSnapshot(): number {
  return count;
}

export function setCartCount(next: number): void {
  const value = Number.isFinite(next) && next > 0 ? Math.floor(next) : 0;

  if (value === count) {
    return;
  }

  count = value;

  if (typeof window !== 'undefined') {
    window.dispatchEvent(new Event(CHANGE_EVENT));
  }
}

export function setCartCountFromCart(cart: CommerceCart): void {
  setCartCount(cart.items.reduce((total, item) => total + Math.max(0, item.quantity), 0));
}

export function useCartCount(): number {
  return useSyncExternalStore(subscribe, getSnapshot, () => 0);
}
