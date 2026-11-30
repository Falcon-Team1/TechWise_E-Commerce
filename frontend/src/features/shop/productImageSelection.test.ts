import { describe, expect, it } from 'vitest';
import { selectPrimaryImage } from './productImageSelection';
import type { ProductImageSummary } from '../../lib/api/techwise';

const image = (overrides: Partial<ProductImageSummary>): ProductImageSummary => ({
  productImageId: 'img-1',
  imageUrl: '/products/example.jpg',
  altText: 'Example',
  caption: null,
  sourceReference: null,
  licenseCode: 'CC0',
  isIllustrative: false,
  ...overrides,
});

describe('DB-backed product image selection', () => {
  it('prefers a non-illustrative recorded product photograph', () => {
    const images = [
      image({ productImageId: 'illustration', isIllustrative: true }),
      image({ productImageId: 'photo' }),
    ];

    expect(selectPrimaryImage(images)?.productImageId).toBe('photo');
  });

  it('does not use an illustrative lifestyle image as a primary product image', () => {
    const images = [image({ productImageId: 'illustration', isIllustrative: true })];

    expect(selectPrimaryImage(images)).toBeNull();
  });

  it('ignores records without a URL and handles an empty catalogue image list', () => {
    expect(selectPrimaryImage([image({ imageUrl: '' })])).toBeNull();
    expect(selectPrimaryImage([])).toBeNull();
    expect(selectPrimaryImage(null)).toBeNull();
  });
});
