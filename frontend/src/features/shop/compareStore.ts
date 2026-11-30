import { useCallback, useSyncExternalStore } from 'react';

/**
 * Client-side comparison shortlist.
 *
 * The shortlist is a shopping preference, not business data: it lives in localStorage so it
 * survives navigation and a reload. The backend remains the authority for what can be compared
 * (`GET /api/v1/compare`) and enforces its own alignment rules.
 */

export interface CompareEntry {
  productId: string;
  name: string;
  brand: string;
  categoryCode: string;
}

export const compareLimit = 4;

const STORAGE_KEY = 'techwise.compare.v1';
const CHANGE_EVENT = 'techwise:compare-changed';

let cache: CompareEntry[] | null = null;

function isEntry(value: unknown): value is CompareEntry {
  if (typeof value !== 'object' || value === null) {
    return false;
  }

  const candidate = value as Partial<CompareEntry>;

  return typeof candidate.productId === 'string'
    && typeof candidate.name === 'string'
    && typeof candidate.brand === 'string'
    && typeof candidate.categoryCode === 'string';
}

function read(): CompareEntry[] {
  if (typeof window === 'undefined') {
    return [];
  }

  const raw = window.localStorage.getItem(STORAGE_KEY);

  if (!raw) {
    return [];
  }

  try {
    const parsed: unknown = JSON.parse(raw);

    if (!Array.isArray(parsed)) {
      window.localStorage.removeItem(STORAGE_KEY);
      return [];
    }

    return parsed.filter(isEntry).slice(0, compareLimit);
  } catch {
    window.localStorage.removeItem(STORAGE_KEY);
    return [];
  }
}

function getSnapshot(): CompareEntry[] {
  cache ??= read();
  return cache;
}

function write(next: CompareEntry[]): void {
  cache = next.slice(0, compareLimit);

  if (typeof window !== 'undefined') {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(cache));
    window.dispatchEvent(new Event(CHANGE_EVENT));
  }
}

function subscribe(listener: () => void): () => void {
  if (typeof window === 'undefined') {
    return () => undefined;
  }

  const handleChange = () => {
    cache = read();
    listener();
  };

  window.addEventListener(CHANGE_EVENT, handleChange);
  window.addEventListener('storage', handleChange);

  return () => {
    window.removeEventListener(CHANGE_EVENT, handleChange);
    window.removeEventListener('storage', handleChange);
  };
}

export function addToCompare(entry: CompareEntry): 'added' | 'exists' | 'full' | 'category' {
  const current = getSnapshot();

  if (current.some((item) => item.productId === entry.productId)) {
    return 'exists';
  }

  if (current.length >= compareLimit) {
    return 'full';
  }

  // The backend rejects cross-category comparisons. Mirror that rule in the shortlist so a user
  // cannot stage a comparison that will always fail, while keeping the backend authoritative.
  if (current.some((item) => item.categoryCode !== entry.categoryCode)) {
    return 'category';
  }

  write([...current, entry]);
  return 'added';
}

export function removeFromCompare(productId: string): void {
  write(getSnapshot().filter((item) => item.productId !== productId));
}

export function clearCompare(): void {
  write([]);
}

export function setCompareEntries(entries: CompareEntry[]): void {
  write(entries);
}

export function useCompare() {
  const entries = useSyncExternalStore(subscribe, getSnapshot, () => []);

  const remove = useCallback((productId: string) => removeFromCompare(productId), []);
  const clear = useCallback(() => clearCompare(), []);

  return {
    entries,
    ids: entries.map((entry) => entry.productId),
    isSelected: (productId: string) => entries.some((entry) => entry.productId === productId),
    add: addToCompare,
    remove,
    clear,
    limit: compareLimit,
    isFull: entries.length >= compareLimit,
  };
}
