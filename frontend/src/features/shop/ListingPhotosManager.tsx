import { useState } from 'react';
import { Badge, Button, LoadingState } from '../../components/ui';
import { useApiResource } from '../../hooks/useApiResource';
import { getListingPhotos, uploadListingPhoto } from '../../lib/api/techwise';
import { formatBytes } from '../../lib/format/bytes';
import { ListingPhotoThumb } from './ListingPhotoThumb';
import shop from './shop.module.css';

const editableStatuses = ['Draft', 'Submitted', 'InReview', 'Eligible'];

/**
 * Seller-selected public photos for one listing. Uploads are re-encoded and stored as database
 * bytes by the backend; this panel shows the stored size next to the original size.
 */
export function ListingPhotosManager({
  listingId,
  statusCode,
}: {
  listingId: string;
  statusCode: string;
}) {
  const photos = useApiResource((signal) => getListingPhotos(listingId, signal), { key: listingId });
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [isError, setIsError] = useState(false);

  const editable = editableStatuses.includes(statusCode) && (photos.data?.length ?? 0) < 4;

  const upload = async (file: File) => {
    setBusy(true);
    setMessage(null);
    setIsError(false);

    try {
      const photo = await uploadListingPhoto(listingId, file);
      setIsError(false);
      setMessage(
        `Stored ${photo.pixelWidth} × ${photo.pixelHeight} JPEG: ${formatBytes(photo.originalSizeBytes)} → ${formatBytes(photo.sizeBytes)}. Metadata was removed by re-encoding.`,
      );
      await photos.reload();
    } catch (error) {
      setIsError(true);
      setMessage(error instanceof Error ? error.message : 'The photo could not be uploaded.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className={shop.photoManager}>
      <div className={shop.photoHead}>
        <Badge tone={statusCode === 'Active' ? 'success' : 'neutral'}>
          Public photos · {photos.data?.length ?? 0}/4
        </Badge>
        {editable ? (
          <label className={shop.photoUpload}>
            Add public photo (PNG/JPEG · max 5 MB)
            <input
              type="file"
              accept="image/png,image/jpeg"
              disabled={busy}
              onChange={(event) => {
                const file = event.target.files?.[0];
                event.target.value = '';

                if (file) {
                  void upload(file);
                }
              }}
            />
          </label>
        ) : null}
      </div>

      {photos.isLoading ? <LoadingState label="Loading photos…" /> : null}

      {photos.data && photos.data.length > 0 ? (
        <ul className={shop.photoGrid}>
          {photos.data.map((photo) => (
            <li key={photo.listingPhotoId} className={shop.photoCell}>
              <ListingPhotoThumb
                listingId={listingId}
                photo={photo}
                alt={`Public photo ${photo.displayOrder + 1} of ${photo.fileName}`}
              />
              <span className={shop.photoMeta}>
                {photo.pixelWidth} × {photo.pixelHeight} · {formatBytes(photo.originalSizeBytes)} →{' '}
                {formatBytes(photo.sizeBytes)}
              </span>
            </li>
          ))}
        </ul>
      ) : (
        <p className={shop.photoHint}>
          No public photo yet. Buyers see the catalogue image until you add one. Invoices and serial
          photos belong in private evidence, not here.
        </p>
      )}

      {statusCode === 'Active' ? (
        <p className={shop.photoHint}>These photos are visible on the public listing.</p>
      ) : null}

      {message ? (
        <p className={shop.photoHint} role="status" data-tone={isError ? 'error' : 'good'}>
          {message}
        </p>
      ) : null}

      {photos.error ? (
        <div className={shop.photoHint}>
          Photos could not be loaded.{' '}
          <Button size="sm" variant="ghost" onClick={() => void photos.reload()}>
            Retry
          </Button>
        </div>
      ) : null}
    </div>
  );
}
