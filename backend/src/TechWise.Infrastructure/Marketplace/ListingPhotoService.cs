using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechWise.Application.Evidence;
using TechWise.Application.Marketplace;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Evidence;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Marketplace;

/// <summary>
/// Seller-selected public listing photos. Only decoded PNG/JPEG images are accepted; the stored copy
/// is a re-encoded JPEG, so EXIF/GPS metadata never reaches a public page. Photos are visible to the
/// seller before publication and to everyone once the listing is live.
/// </summary>
public sealed class ListingPhotoService(
    TechWiseDbContext context,
    IOptions<EvidenceStorageOptions> options) : IListingPhotoService
{
    public const int MaxPhotos = 4;

    private readonly EvidenceStorageOptions settings = options.Value;

    private static readonly HashSet<string> AllowedListingStatuses = new(StringComparer.Ordinal)
    {
        ListingStatusCodes.Draft,
        ListingStatusCodes.Submitted,
        ListingStatusCodes.InReview,
        ListingStatusCodes.Eligible
    };

    public async Task<ListingPhotoResult> AddAsync(
        Guid sellerId,
        Guid listingId,
        EvidenceUpload upload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(upload);

        var listing = await context.ResaleListings
            .AsNoTracking()
            .Where(candidate => candidate.ResaleListingId == listingId && candidate.SellerUserId == sellerId)
            .Select(candidate => new { candidate.StatusCode })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (listing is null)
        {
            return new ListingPhotoResult(null, "not_owner", "Public photos can only be added to your own listing.");
        }

        if (!AllowedListingStatuses.Contains(listing.StatusCode))
        {
            return new ListingPhotoResult(null, "photo_not_allowed",
                "Public photos can be added before the listing is published. This listing is already live or closed.");
        }

        if (upload.SizeBytes <= 0)
        {
            return new ListingPhotoResult(null, EvidenceStorageErrorCodes.Empty, "The selected photo is empty.");
        }

        if (upload.SizeBytes > settings.MaxBytes)
        {
            return new ListingPhotoResult(null, EvidenceStorageErrorCodes.TooLarge,
                $"The selected photo exceeds the {settings.MaxBytes} byte limit.");
        }

        var original = await ReadBoundedAsync(upload.Content, settings.MaxBytes, cancellationToken).ConfigureAwait(false);

        if (original is null)
        {
            return new ListingPhotoResult(null, EvidenceStorageErrorCodes.TooLarge,
                $"The selected photo exceeds the {settings.MaxBytes} byte limit.");
        }

        if (!EvidenceImageProcessor.TryProcess(original, out var processed, out var error) || processed is null)
        {
            return new ListingPhotoResult(null, EvidenceStorageErrorCodes.UnsupportedType,
                error ?? "Only PNG and JPEG photographs can be published.");
        }

        var count = await context.ListingPhotos
            .CountAsync(photo => photo.ResaleListingId == listingId, cancellationToken)
            .ConfigureAwait(false);

        if (count >= MaxPhotos)
        {
            return new ListingPhotoResult(null, "too_many_photos", $"A listing can show at most {MaxPhotos} photos.");
        }

        var now = DateTimeOffset.UtcNow;
        var id = Guid.CreateVersion7();

        var entity = new ListingPhoto
        {
            ListingPhotoId = id,
            ResaleListingId = listingId,
            FileName = SanitiseFileName(upload.FileName) ?? "listing-photo.jpg",
            ContentType = "image/jpeg",
            OriginalSizeBytes = original.LongLength,
            SizeBytes = processed.Content.LongLength,
            PixelWidth = processed.Width,
            PixelHeight = processed.Height,
            Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(processed.Content))
                .ToLowerInvariant(),
            DisplayOrder = count,
            CreatedAt = now,
            Content = processed.Content
        };

        context.ListingPhotos.Add(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new ListingPhotoResult(Map(entity), null, null);
    }

    public async Task<IReadOnlyList<ListingPhotoSummary>> ListAsync(
        Guid listingId,
        Guid? viewerId,
        bool isReviewer,
        CancellationToken cancellationToken = default)
    {
        var listing = await context.ResaleListings
            .AsNoTracking()
            .Where(candidate => candidate.ResaleListingId == listingId)
            .Select(candidate => new { candidate.StatusCode, candidate.SellerUserId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (listing is null)
        {
            return [];
        }

        var isOwner = viewerId is not null && listing.SellerUserId == viewerId;

        if (!isOwner && !isReviewer && !ListingStatusCodes.Live.Contains(listing.StatusCode))
        {
            return [];
        }

        var photos = await context.ListingPhotos
            .AsNoTracking()
            .Where(photo => photo.ResaleListingId == listingId)
            .OrderBy(photo => photo.DisplayOrder)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return photos.Select(Map).ToList();
    }

    public async Task<ListingPhotoContent?> OpenAsync(
        Guid listingId,
        Guid photoId,
        Guid? viewerId,
        bool isReviewer,
        CancellationToken cancellationToken = default)
    {
        var listing = await context.ResaleListings
            .AsNoTracking()
            .Where(candidate => candidate.ResaleListingId == listingId)
            .Select(candidate => new { candidate.StatusCode, candidate.SellerUserId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (listing is null)
        {
            return null;
        }

        var isOwner = viewerId is not null && listing.SellerUserId == viewerId;

        if (!isOwner && !isReviewer && !ListingStatusCodes.Live.Contains(listing.StatusCode))
        {
            return null;
        }

        var photo = await context.ListingPhotos
            .AsNoTracking()
            .Where(candidate => candidate.ResaleListingId == listingId && candidate.ListingPhotoId == photoId)
            .Select(candidate => new { candidate.Content, candidate.ContentType, candidate.FileName, candidate.SizeBytes })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (photo is null)
        {
            return null;
        }

        return new ListingPhotoContent(
            new MemoryStream(photo.Content, writable: false),
            photo.ContentType,
            photo.FileName,
            photo.SizeBytes);
    }

    private static ListingPhotoSummary Map(ListingPhoto photo) =>
        new(
            photo.ListingPhotoId,
            photo.ResaleListingId,
            photo.FileName,
            photo.ContentType,
            photo.OriginalSizeBytes,
            photo.SizeBytes,
            photo.PixelWidth,
            photo.PixelHeight,
            photo.DisplayOrder,
            photo.CreatedAt,
            $"/api/v1/marketplace/listings/{photo.ResaleListingId}/photos/{photo.ListingPhotoId}/file");

    private static async Task<byte[]?> ReadBoundedAsync(
        Stream source,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long total = 0;
        int read;

        while ((read = await source.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            total += read;

            if (total > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string? SanitiseFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        var lastSegment = fileName.Split('/', '\\').Last().Trim();
        var builder = new System.Text.StringBuilder(lastSegment.Length);

        foreach (var character in lastSegment)
        {
            if (char.IsLetterOrDigit(character) || character is ' ' or '.' or '-' or '_')
            {
                builder.Append(character);
            }
        }

        var cleaned = builder.ToString().Trim().Trim('.');

        return cleaned.Length is 0 or > 120 ? null : cleaned;
    }
}
