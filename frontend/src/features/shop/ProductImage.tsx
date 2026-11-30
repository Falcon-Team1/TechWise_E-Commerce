import { useState } from 'react';
import type { ProductImageSummary } from '../../lib/api/techwise';
import { readableLabel } from '../../lib/format/labels';
import styles from './shop.module.css';

/**
 * Catalogue imagery. A photograph is only shown when a database record points at a real,
 * product-specific image. When there is none, the catalogue says so plainly instead of drawing or
 * generating artwork that could be mistaken for the product.
 */

export interface ProductImageProps {
  categoryCode: string;
  categoryName?: string;
  brand: string;
  name: string;
  /** Database-owned image metadata from the catalogue API. */
  image?: ProductImageSummary | null;
  /**
   * Allow an explicitly illustrative DB image in a secondary gallery or when explicitly enabled.
   */
  allowIllustrative?: boolean;
  /** Show the small source chip over the image. Hidden in dense surfaces such as compare. */
  showProvenance?: boolean;
  className?: string;
}

export function ProductImage({
  categoryCode,
  categoryName,
  brand,
  name,
  image,
  allowIllustrative = false,
  showProvenance = false,
  className,
}: ProductImageProps) {
  const label = categoryName ?? categoryCode.replace(/_/g, ' ');
  const recordedImage = image && (!image.isIllustrative || allowIllustrative) && image.imageUrl
    ? image
    : null;
  const resolvedUrl = recordedImage?.imageUrl;
  const resolvedAlt = recordedImage?.altText ?? `${brand} ${name}`;
  const [failedUrl, setFailedUrl] = useState<string | null>(null);
  const failed = Boolean(resolvedUrl) && failedUrl === resolvedUrl;

  if (resolvedUrl && !failed && recordedImage) {
    const provenance = [
      recordedImage.isIllustrative ? 'Illustrative' : 'Catalogue photograph',
      recordedImage.licenseCode ? readableLabel(recordedImage.licenseCode) : 'source recorded in catalogue',
    ].join(' · ');

    return (
      <div className={[styles.productMedia, className].filter(Boolean).join(' ')}>
        <img
          src={resolvedUrl}
          alt={resolvedAlt}
          title={[recordedImage.caption, recordedImage.sourceReference, recordedImage.licenseCode]
            .filter(Boolean)
            .join(' · ') || undefined}
          loading="lazy"
          decoding="async"
          onError={() => setFailedUrl(resolvedUrl)}
        />
        {showProvenance ? <span className={styles.imageProvenance}>{provenance}</span> : null}
      </div>
    );
  }

  return (
    <div
      className={[styles.productMedia, styles.productMediaEmpty, className].filter(Boolean).join(' ')}
      role="img"
      aria-label={`${brand} ${name} — no product photograph available`}
    >
      <div className={styles.noPhoto}>
        <span className={styles.noPhotoMark} aria-hidden="true">
          {brand.slice(0, 2).toUpperCase()}
        </span>
        <span className={styles.noPhotoText}>No product photograph</span>
        <span className={styles.noPhotoMeta}>{label}</span>
      </div>
      {showProvenance ? <span className={styles.imageProvenance}>No image on file</span> : null}
    </div>
  );
}
