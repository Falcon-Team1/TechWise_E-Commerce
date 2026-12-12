import { useEffect, useState } from 'react';
import { fetchListingPhoto, type ListingPhotoSummary } from '../../lib/api/techwise';
import shop from './shop.module.css';

/**
 * Renders one listing photo through the access-checked endpoint. The URL is a blob created from an
 * authenticated fetch, so a draft listing's photo is visible to its owner without becoming public.
 */
export function ListingPhotoThumb({
  listingId,
  photo,
  alt,
}: {
  listingId: string;
  photo: ListingPhotoSummary;
  alt: string;
}) {
  const [src, setSrc] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let cancelled = false;
    let objectUrl: string | undefined;

    fetchListingPhoto(listingId, photo.listingPhotoId)
      .then((blob) => {
        if (cancelled) return;

        objectUrl = URL.createObjectURL(blob);
        setSrc(objectUrl);
      })
      .catch(() => {
        if (!cancelled) setFailed(true);
      });

    return () => {
      cancelled = true;

      if (objectUrl) {
        URL.revokeObjectURL(objectUrl);
      }
    };
  }, [listingId, photo.listingPhotoId]);

  if (failed) {
    return (
      <span className={shop.photoPlaceholder} role="img" aria-label="Listing photo could not be loaded">
        Photo unavailable
      </span>
    );
  }

  if (!src) {
    return <span className={shop.photoPlaceholder} aria-hidden="true" />;
  }

  return <img className={shop.photoThumb} src={src} alt={alt} loading="lazy" />;
}
