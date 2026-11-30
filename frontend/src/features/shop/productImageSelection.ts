import type { ProductImageSummary } from '../../lib/api/techwise';

/**
 * Choose the primary product photograph from DB-owned image metadata, never from a filename.
 * Illustrative/lifestyle photographs are not promoted to primary product imagery.
 */
export function selectPrimaryImage(
  images?: ProductImageSummary[] | null,
): ProductImageSummary | null {
  if (!images?.length) {
    return null;
  }

  return images.find((image) => image.imageUrl && !image.isIllustrative) ?? null;
}
