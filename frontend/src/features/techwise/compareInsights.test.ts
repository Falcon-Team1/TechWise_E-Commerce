import { describe, expect, it } from 'vitest';
import { buildCompareInsights } from './compareInsights';
import type { ComparisonResult } from '../../lib/api/techwise';

const result: ComparisonResult = {
  products: [
    {
      productId: 'p1',
      name: 'Alpha',
      brand: 'North',
      modelNumber: 'A1',
      categoryCode: 'laptops',
      categoryName: 'Laptops',
      referencePrice: 1000,
      currencyCode: 'EGP',
      reviewCount: 10,
      averageRating: 4.5,
      verifiedFactCount: 8,
      unsourcedFactCount: 0,
      containsDemoData: false,
      images: [],
    },
    {
      productId: 'p2',
      name: 'Beta',
      brand: 'South',
      modelNumber: 'B1',
      categoryCode: 'laptops',
      categoryName: 'Laptops',
      referencePrice: 2000,
      currencyCode: 'EGP',
      reviewCount: 0,
      averageRating: null,
      verifiedFactCount: 3,
      unsourcedFactCount: 2,
      containsDemoData: true,
      images: [],
    },
  ],
  attributes: [
    {
      group: 'Specifications',
      attributeCode: 'ram',
      displayName: 'Memory',
      unit: 'GB',
      hasDifference: true,
      values: [
        { displayValue: '16', verificationStatus: 'Verified', isMissing: false },
        { displayValue: null, verificationStatus: 'Unknown', isMissing: true },
      ],
    },
    {
      group: 'Specifications',
      attributeCode: 'brand',
      displayName: 'Brand',
      unit: null,
      hasDifference: false,
      values: [
        { displayValue: 'North', verificationStatus: 'Verified', isMissing: false },
        { displayValue: 'South', verificationStatus: 'Verified', isMissing: false },
      ],
    },
  ],
  notices: [],
};

describe('comparison decision insights', () => {
  it('shows only backend-flagged differences and preserves missing values', () => {
    const insights = buildCompareInsights(result);

    expect(insights.keyDifferences).toHaveLength(1);
    expect(insights.keyDifferences[0]?.label).toBe('Memory');
    expect(insights.keyDifferences[0]?.values[1]?.value).toBe('Not recorded');
  });

  it('orders recorded prices without declaring a universal value winner', () => {
    const insights = buildCompareInsights(result);

    expect(insights.priceRows.map((row) => row.productId)).toEqual(['p1', 'p2']);
    expect(insights.priceDetail).toContain('not checkout totals or a universal value verdict');
  });

  it('derives recorded strengths and cautions from truth fields only', () => {
    const insights = buildCompareInsights(result);
    const strengthText = insights.strengths.map((item) => `${item.title} ${item.detail}`).join(' ');
    const cautionText = insights.cautions.map((item) => `${item.title} ${item.detail}`).join(' ');

    expect(strengthText).toContain('Most recorded evidence: North Alpha');
    expect(strengthText).toContain('Lowest recorded reference price: North Alpha');
    expect(strengthText).toContain('Highest recorded review average');
    expect(cautionText).toContain('Unsourced values remain in the matrix');
    expect(cautionText).toContain('Demo-labelled compatibility data');
    expect(cautionText).toContain('Unknown facts stay unknown');
    expect(strengthText).not.toContain('better specification');
    expect(strengthText).not.toContain('best value');
  });

  it('handles an empty shortlist without inventing insight', () => {
    const insights = buildCompareInsights({ products: [], attributes: [], notices: [] });

    expect(insights.keyDifferences).toEqual([]);
    expect(insights.priceRows).toEqual([]);
    expect(insights.strengths).toEqual([]);
    expect(insights.cautions).toEqual([]);
    expect(insights.priceDetail).toContain('No product');
  });
});
