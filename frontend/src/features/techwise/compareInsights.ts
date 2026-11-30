import {
  formatMoney,
  type ComparisonProduct,
  type ComparisonResult,
} from '../../lib/api/techwise';

export interface CompareValueLine {
  productId: string;
  label: string;
  value: string;
}

export interface CompareKeyDifference {
  label: string;
  values: CompareValueLine[];
}

export interface CompareInsight {
  title: string;
  detail: string;
}

export interface CompareInsights {
  keyDifferences: CompareKeyDifference[];
  priceRows: CompareValueLine[];
  priceDetail: string;
  strengths: CompareInsight[];
  cautions: CompareInsight[];
  truthRows: CompareValueLine[];
}

function label(product: ComparisonProduct): string {
  return `${product.brand} ${product.name}`;
}

function money(product: ComparisonProduct): string {
  return formatMoney(product.referencePrice, product.currencyCode ?? undefined);
}

function joined(products: ComparisonProduct[]): string {
  return products.map(label).join(', ');
}

function missingCount(attributeValues: { isMissing: boolean }[], index: number): number {
  return attributeValues[index]?.isMissing ? 1 : 0;
}

/**
 * Derive honest decision context from the backend comparison payload.
 *
 * Raw specification numbers are deliberately not ranked: the application has no authoritative rule
 * that says a higher or lower value is better for every user. Price direction is factual, and fact
 * provenance is factual. Everything else is presented as recorded evidence and gaps.
 */
export function buildCompareInsights(result: ComparisonResult): CompareInsights {
  const products = result.products;

  const keyDifferences = result.attributes
    .filter((attribute) => attribute.hasDifference)
    .slice(0, 6)
    .map((attribute) => ({
      label: attribute.displayName,
      values: attribute.values.map((value, index) => ({
        productId: products[index]?.productId ?? `unknown-${index}`,
        label: products[index] ? label(products[index]!) : `Product ${index + 1}`,
        value: value.isMissing ? 'Not recorded' : value.displayValue ?? '—',
      })),
    }));

  const priced = products
    .filter((product) => product.referencePrice !== null)
    .sort((left, right) => (left.referencePrice ?? 0) - (right.referencePrice ?? 0));
  const priceRows = priced.map((product) => ({
    productId: product.productId,
    label: label(product),
    value: money(product),
  }));

  const priceDetail = priced.length === 0
    ? 'No product in this shortlist has a recorded reference price.'
    : priced.length === 1
      ? 'Only one recorded reference price is available; it is not a comparison.'
      : `${label(priced[0]!)} records the lowest reference price (${money(priced[0]!)}). Reference prices are catalogue facts, not checkout totals or a universal value verdict.`;

  const strengths: CompareInsight[] = [];
  const cautions: CompareInsight[] = [];

  const maxVerified = products.reduce((max, product) => Math.max(max, product.verifiedFactCount), 0);
  if (maxVerified > 0) {
    const leaders = products.filter((product) => product.verifiedFactCount === maxVerified);

    strengths.push({
      title: leaders.length === 1 ? `Most recorded evidence: ${label(leaders[0]!)}` : 'Most recorded evidence: tied',
      detail: `${maxVerified} verified fact value${maxVerified === 1 ? '' : 's'} across the compared attributes (${joined(leaders)}).`,
    });
  }

  const withoutUnsourced = products.filter((product) => product.unsourcedFactCount === 0);
  if (withoutUnsourced.length > 0) {
    strengths.push({
      title: 'No unsourced facts in at least one candidate',
      detail: `${joined(withoutUnsourced)} record no unsourced fact values in the comparison payload.`,
    });
  }

  const rated = products
    .filter((product) => product.averageRating !== null && product.reviewCount > 0)
    .sort((left, right) => (right.averageRating ?? 0) - (left.averageRating ?? 0));
  if (rated.length > 0) {
    strengths.push({
      title: `Highest recorded review average: ${label(rated[0]!)}`,
      detail: `${rated[0]!.averageRating?.toFixed(1)} across ${rated[0]!.reviewCount} review${rated[0]!.reviewCount === 1 ? '' : 's'}. Review evidence is separate from product truth.`,
    });
  }

  if (priced.length > 0) {
    strengths.push({
      title: `Lowest recorded reference price: ${label(priced[0]!)}`,
      detail: `${money(priced[0]!)}. This is a price fact only; value depends on the priorities you supply in Help me choose.`,
    });
  }

  const unsourced = products.filter((product) => product.unsourcedFactCount > 0);
  if (unsourced.length > 0) {
    cautions.push({
      title: 'Unsourced values remain in the matrix',
      detail: `${joined(unsourced)} include unsourced fact values. They are shown with their verification state, not promoted to verified facts.`,
    });
  }

  const demoLabelled = products.filter((product) => product.containsDemoData);
  if (demoLabelled.length > 0) {
    cautions.push({
      title: 'Demo-labelled compatibility data',
      detail: `${joined(demoLabelled)} include DemoDataset-labelled compatibility entries. An absent relationship remains Unknown; it is never reverse-inferred.`,
    });
  }

  const unreviewed = products.filter((product) => product.averageRating === null || product.reviewCount === 0);
  if (unreviewed.length > 0) {
    cautions.push({
      title: 'No review evidence recorded',
      detail: `${joined(unreviewed)} have no review average or no reviews. No rating has been estimated for them.`,
    });
  }

  const missingCounts = products
    .map((product) => ({
      product,
      count: result.attributes.reduce(
        (total, attribute) => total + missingCount(attribute.values, products.indexOf(product)),
        0,
      ),
    }))
    .filter((item) => item.count > 0);
  if (missingCounts.length > 0) {
    cautions.push({
      title: 'Unknown facts stay unknown',
      detail: `${missingCounts.map((item) => `${label(item.product)} (${item.count})`).join(', ')} comparison field${missingCounts.reduce((sum, item) => sum + item.count, 0) === 1 ? '' : 's'} are not recorded by the catalogue.`,
    });
  }

  const truthRows = products.map((product) => ({
    productId: product.productId,
    label: label(product),
    value: `${product.verifiedFactCount} verified · ${product.unsourcedFactCount} unsourced${product.containsDemoData ? ' · demo-labelled data' : ''}`,
  }));

  return {
    keyDifferences,
    priceRows,
    priceDetail,
    strengths,
    cautions,
    truthRows,
  };
}
