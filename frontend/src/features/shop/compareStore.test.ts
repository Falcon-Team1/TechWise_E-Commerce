// @vitest-environment jsdom
import { beforeEach, describe, expect, it } from 'vitest';
import {
  addToCompare,
  clearCompare,
  compareLimit,
  removeFromCompare,
  setCompareEntries,
} from './compareStore';

const product = (id: string) => ({
  productId: id,
  name: `Product ${id}`,
  brand: 'Falcon',
  categoryCode: 'laptops',
});

describe('comparison shortlist', () => {
  beforeEach(() => {
    window.localStorage.clear();
    setCompareEntries([]);
  });

  it('adds entries without duplicates and persists them', () => {
    expect(addToCompare(product('a'))).toBe('added');
    expect(addToCompare(product('a'))).toBe('exists');

    const stored = JSON.parse(window.localStorage.getItem('techwise.compare.v1') ?? '[]');
    expect(stored).toHaveLength(1);
    expect(stored[0].productId).toBe('a');
  });

  it('enforces the four-product comparison limit', () => {
    for (let index = 0; index < compareLimit; index++) {
      expect(addToCompare(product(`p${index}`))).toBe('added');
    }

    expect(addToCompare(product('overflow'))).toBe('full');
  });

  it('refuses a cross-category shortlist before it reaches the backend', () => {
    expect(addToCompare(product('a'))).toBe('added');
    expect(addToCompare({ ...product('b'), categoryCode: 'smartphones' })).toBe('category');

    const stored = JSON.parse(window.localStorage.getItem('techwise.compare.v1') ?? '[]');
    expect(stored).toHaveLength(1);
    expect(stored[0].productId).toBe('a');
  });

  it('removes and clears entries', () => {
    addToCompare(product('a'));
    addToCompare(product('b'));

    removeFromCompare('a');
    expect(JSON.parse(window.localStorage.getItem('techwise.compare.v1') ?? '[]')).toHaveLength(1);

    clearCompare();
    expect(window.localStorage.getItem('techwise.compare.v1')).toBe('[]');
  });
});
