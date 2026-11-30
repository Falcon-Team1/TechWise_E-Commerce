using Microsoft.EntityFrameworkCore;
using TechWise.Application.Ownership;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Ownership;

/// <summary>
/// Ownership and lifecycle reads and writes.
/// <para>
/// Current ownership is always derived from the open ownership period; the product asset has no
/// owner column (LP-05). Periods belonging to anyone else are masked so no previous owner's
/// personal data reaches a later owner (BR-08). Role membership grants no access here: access is
/// ownership-based.
/// </para>
/// </summary>
public sealed class OwnershipService(TechWiseDbContext context, TimeProvider timeProvider) : IOwnershipService
{
    // Registering an asset is a user declaration, not a platform sale. Writing the platform channel
    // here would fabricate provenance and satisfy the resale platform-origin rule without a purchase.
    private const string AcquisitionChannel = AcquisitionChannelCodes.SelfRegistered;

    public async Task<IReadOnlyList<AssetSummary>> GetMyAssetsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var rows = await context.OwnershipPeriods
            .AsNoTracking()
            .Where(period => period.UserId == userId
                             && period.StatusCode == OwnershipPeriodStatusCodes.Active
                             && period.PeriodEndAt == null)
            .Select(period => new
            {
                period.ProductAssetId,
                period.PeriodStartAt,
                Asset = period.ProductAsset!,
                Product = period.ProductAsset!.Product!
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var assetIds = rows.Select(row => row.ProductAssetId).ToList();

        var listings = await context.ResaleListings
            .AsNoTracking()
            .Where(listing => assetIds.Contains(listing.ProductAssetId))
            .OrderByDescending(listing => listing.UpdatedAt)
            .Select(listing => new { listing.ProductAssetId, listing.StatusCode })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(row => new AssetSummary(
                row.ProductAssetId,
                row.Asset.ProductId,
                row.Product.Name,
                row.Product.BrandReference,
                row.Product.ModelNumber,
                row.Asset.ConditionGradeCode,
                row.Asset.StatusCode,
                row.Asset.FirstAcquiredAt,
                row.PeriodStartAt,
                listings.FirstOrDefault(listing => listing.ProductAssetId == row.ProductAssetId)?.StatusCode))
            .OrderByDescending(summary => summary.OwnedSince)
            .ToList();
    }

    public async Task<AssetAccessResult> GetAssetAsync(
        Guid assetId,
        Guid userId,
        bool isAdministrator,
        CancellationToken cancellationToken = default)
    {
        var asset = await context.ProductAssets
            .AsNoTracking()
            .Include(item => item.Product)
            .Include(item => item.OwnershipPeriods)
            .Include(item => item.BlockingConditions)
            .Include(item => item.Listings)
            .Include(item => item.Identifiers)
            .Include(item => item.ConditionClaims)
            .Include(item => item.ConditionAssessments)
            .FirstOrDefaultAsync(item => item.ProductAssetId == assetId, cancellationToken)
            .ConfigureAwait(false);

        if (asset is null)
        {
            return new AssetAccessResult(null, Exists: false, Forbidden: false);
        }

        var activePeriod = asset.OwnershipPeriods
            .Where(period => period.StatusCode == OwnershipPeriodStatusCodes.Active && period.PeriodEndAt is null)
            .OrderByDescending(period => period.PeriodStartAt)
            .FirstOrDefault();

        var isOwner = activePeriod is not null && activePeriod.UserId == userId;

        if (!isOwner && !isAdministrator)
        {
            return new AssetAccessResult(null, Exists: true, Forbidden: true);
        }

        var activeListing = asset.Listings
            .OrderByDescending(listing => listing.UpdatedAt)
            .FirstOrDefault();

        var identifier = asset.Identifiers
            .OrderBy(item => item.RecordedAt)
            .LastOrDefault();

        var conditionClaim = asset.ConditionClaims
            .OrderByDescending(claim => claim.ClaimedAt)
            .FirstOrDefault();

        var conditionAssessment = asset.ConditionAssessments
            .Where(assessment => !assessment.IsSuperseded)
            .OrderByDescending(assessment => assessment.AssessedAt)
            .FirstOrDefault();

        var origin = await context.Purchases
            .AsNoTracking()
            .Where(purchase => purchase.ProductAssetId == asset.ProductAssetId)
            .OrderBy(purchase => purchase.PurchasedAt)
            .Select(purchase => new { purchase.AcquisitionChannelCode, purchase.PurchasedAt })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var listingIds = asset.Listings.Select(listing => listing.ResaleListingId).ToList();

        var priceHistory = await context.PriceRecords
            .AsNoTracking()
            .Where(record => record.ResaleListingId != null && listingIds.Contains(record.ResaleListingId.Value))
            .OrderBy(record => record.RecordedAt)
            .Select(record => new AssetPriceView(
                record.PriceTypeCode,
                record.Amount,
                record.CurrencyCode,
                record.SourceReference,
                record.RecordedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var history = asset.OwnershipPeriods
            .OrderByDescending(period => period.PeriodStartAt)
            .Select(period => new OwnershipPeriodView(
                Holder: period.UserId == userId ? "You" : "Previous owner",
                IsRequester: period.UserId == userId,
                period.PeriodStartAt,
                period.PeriodEndAt,
                period.StatusCode))
            .ToList();

        var detail = new AssetDetail(
            asset.ProductAssetId,
            asset.ProductId,
            asset.Product?.Name ?? string.Empty,
            asset.Product?.BrandReference ?? string.Empty,
            asset.Product?.ModelNumber ?? string.Empty,
            asset.Product?.Description,
            asset.Product?.ReferencePrice,
            asset.Product?.CurrencyCode ?? "EGP",
            asset.ConditionGradeCode,
            asset.StatusCode,
            asset.FirstAcquiredAt,
            activePeriod?.PeriodStartAt ?? asset.FirstAcquiredAt,
            asset.OwnershipPeriods.Count,
            asset.BlockingConditions.Any(condition => condition.IsBlocking && condition.ResolvedAt is null),
            activeListing?.StatusCode,
            history,
            ActiveListingId: activeListing?.ResaleListingId,
            IdentifierType: identifier?.IdentifierTypeCode,
            IdentifierValue: identifier?.IdentifierValue,
            OriginChannel: origin?.AcquisitionChannelCode,
            OriginPurchasedAt: origin?.PurchasedAt,
            ConditionClaimGrade: conditionClaim?.ClaimedGradeCode,
            ConditionClaimStatement: conditionClaim?.Statement,
            ConditionClaimedAt: conditionClaim?.ClaimedAt,
            ConditionAssessedAt: conditionAssessment?.AssessedAt,
            ConditionAssessmentDetail: conditionAssessment?.Detail,
            PriceHistory: priceHistory);

        return new AssetAccessResult(detail, Exists: true, Forbidden: false);
    }

    public async Task<TimelineAccessResult> GetTimelineAsync(
        Guid assetId,
        Guid userId,
        bool isAdministrator,
        CancellationToken cancellationToken = default)
    {
        var asset = await context.ProductAssets
            .AsNoTracking()
            .Include(item => item.Product)
            .Include(item => item.OwnershipPeriods)
            .FirstOrDefaultAsync(item => item.ProductAssetId == assetId, cancellationToken)
            .ConfigureAwait(false);

        if (asset is null)
        {
            return new TimelineAccessResult(null, Exists: false, Forbidden: false);
        }

        // Only the current owner may read the private lifecycle timeline. Historical periods are
        // retained for the asset, but a previous owner must not gain access to later custodians'
        // private information by virtue of an old period.
        var isOwner = asset.OwnershipPeriods.Any(period =>
            period.UserId == userId
            && period.StatusCode == OwnershipPeriodStatusCodes.Active
            && period.PeriodEndAt is null);

        if (!isOwner && !isAdministrator)
        {
            return new TimelineAccessResult(null, Exists: true, Forbidden: true);
        }

        var events = new List<LifecycleEvent>();

        var purchases = await context.Purchases
            .AsNoTracking()
            .Where(purchase => purchase.ProductAssetId == assetId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var purchase in purchases)
        {
            events.Add(new LifecycleEvent(
                "purchase",
                "Acquired on the platform",
                $"{AcquisitionChannelLabel(purchase.AcquisitionChannelCode)} recorded.",
                purchase.PurchasedAt,
                IsMasked: false));
        }

        foreach (var period in asset.OwnershipPeriods)
        {
            var isRequesterPeriod = period.UserId == userId;

            events.Add(new LifecycleEvent(
                "ownership",
                isRequesterPeriod ? "Ownership period started (you)" : "Ownership period started",
                period.PeriodEndAt is null
                    ? "This period is open."
                    : "This period closed when ownership transferred.",
                period.PeriodStartAt,
                IsMasked: !isRequesterPeriod));

            if (period.PeriodEndAt is { } endedAt)
            {
                events.Add(new LifecycleEvent(
                    "ownership",
                    isRequesterPeriod ? "Ownership period ended (you)" : "Ownership period ended",
                    "Historical periods are retained and are never deleted.",
                    endedAt,
                    IsMasked: !isRequesterPeriod));
            }
        }

        var transfers = await context.OwnershipTransfers
            .AsNoTracking()
            .Where(transfer => transfer.ProductAssetId == assetId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var transfer in transfers)
        {
            var isRequesterTransfer = transfer.NewOwnerUserId == userId;

            events.Add(new LifecycleEvent(
                "transfer",
                "Ownership transferred",
                isRequesterTransfer
                    ? "Ownership transferred to you."
                    : "Ownership transferred to another account. Counterparty details are not disclosed.",
                transfer.TransferredAt,
                IsMasked: !isRequesterTransfer));
        }

        if (asset.FirstAcquiredAt != default)
        {
            events.Add(new LifecycleEvent(
                "asset",
                "Product asset registered",
                "Product asset identity is stable for the life of the device.",
                asset.FirstAcquiredAt,
                IsMasked: false));
        }

        return new TimelineAccessResult(
            events.OrderByDescending(item => item.OccurredAt).ToList(),
            Exists: true,
            Forbidden: false);
    }

    public async Task<UsageAccessResult> GetUsageAsync(
        Guid assetId,
        Guid userId,
        bool isAdministrator,
        CancellationToken cancellationToken = default)
    {
        var ownerId = await context.OwnershipPeriods
            .AsNoTracking()
            .Where(period => period.ProductAssetId == assetId
                             && period.StatusCode == OwnershipPeriodStatusCodes.Active
                             && period.PeriodEndAt == null)
            .Select(period => (Guid?)period.UserId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var assetExists = await context.ProductAssets
            .AnyAsync(asset => asset.ProductAssetId == assetId, cancellationToken)
            .ConfigureAwait(false);

        if (!assetExists)
        {
            return new UsageAccessResult(null, Exists: false, Forbidden: false);
        }

        if (ownerId != userId && !isAdministrator)
        {
            return new UsageAccessResult(null, Exists: true, Forbidden: true);
        }

        var entries = await context.UsageRecords
            .AsNoTracking()
            .Where(record => record.ProductAssetId == assetId)
            .OrderByDescending(record => record.RecordedAt)
            .Select(record => new UsageEntry(
                record.UsageRecordId,
                record.UsageMetricCode,
                record.Value,
                record.UnitCode,
                record.Notes,
                record.RecordedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new UsageAccessResult(entries, Exists: true, Forbidden: false);
    }

    public async Task<UsageEntry?> AddUsageAsync(
        Guid assetId,
        Guid userId,
        AddUsageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var activePeriod = await context.OwnershipPeriods
            .FirstOrDefaultAsync(period => period.ProductAssetId == assetId
                                           && period.UserId == userId
                                           && period.StatusCode == OwnershipPeriodStatusCodes.Active
                                           && period.PeriodEndAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (activePeriod is null)
        {
            return null;
        }

        var metricCode = (request.MetricCode ?? string.Empty).Trim();

        if (metricCode.Length is < 2 or > 64)
        {
            return null;
        }

        var record = new UsageRecord
        {
            ProductAssetId = assetId,
            UsageMetricCode = metricCode,
            Value = request.Value,
            UnitCode = request.UnitCode?.Trim(),
            Notes = request.Notes?.Trim(),
            RecordedAt = timeProvider.GetUtcNow(),
            RecordedByUserId = userId
        };

        context.UsageRecords.Add(record);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new UsageEntry(record.UsageRecordId, record.UsageMetricCode, record.Value, record.UnitCode, record.Notes, record.RecordedAt);
    }

    public async Task<RegisterAssetResult> RegisterAssetAsync(
        Guid userId,
        RegisterAssetRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var product = await context.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ProductId == request.ProductId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return new RegisterAssetResult(null, "product_not_found", "The product does not exist.");
        }

        var now = timeProvider.GetUtcNow();

        var asset = new ProductAsset
        {
            ProductId = product.ProductId,
            StatusCode = AssetStatusCodeCodes.InCustody,
            FirstAcquiredAt = now,
            RegisteredAt = now,
            ConditionGradeCode = ConditionGradeCodes.NotAssessed
        };

        if (!string.IsNullOrWhiteSpace(request.IdentifierTypeCode)
            && !string.IsNullOrWhiteSpace(request.IdentifierValue))
        {
            asset.Identifiers.Add(new ProductAssetIdentifier
            {
                IdentifierTypeCode = request.IdentifierTypeCode.Trim(),
                IdentifierValue = request.IdentifierValue.Trim(),
                RecordedAt = now
            });
        }

        var purchase = new Purchase
        {
            ProductAssetId = asset.ProductAssetId,
            PurchaserUserId = userId,
            AcquisitionChannelCode = AcquisitionChannel,
            Amount = product.ReferencePrice,
            CurrencyCode = product.CurrencyCode,
            PurchasedAt = now
        };

        var period = new OwnershipPeriod
        {
            ProductAssetId = asset.ProductAssetId,
            UserId = userId,
            PeriodStartAt = now,
            StatusCode = OwnershipPeriodStatusCodes.Active,
            OriginatingPurchaseId = purchase.PurchaseId
        };

        context.ProductAssets.Add(asset);
        context.Purchases.Add(purchase);
        context.OwnershipPeriods.Add(period);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new RegisterAssetResult(
            new AssetSummary(
                asset.ProductAssetId,
                product.ProductId,
                product.Name,
                product.BrandReference,
                product.ModelNumber,
                asset.ConditionGradeCode,
                asset.StatusCode,
                asset.FirstAcquiredAt,
                period.PeriodStartAt,
                null),
            null,
            null);
    }

    public async Task<SubmitReviewResult> SubmitReviewAsync(
        Guid userId,
        SubmitReviewRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Rating is < 1 or > 5)
        {
            return new SubmitReviewResult(null, "invalid_rating", "Rating must be between 1 and 5.");
        }

        var body = (request.Body ?? string.Empty).Trim();

        if (body.Length is < 10 or > 4000)
        {
            return new SubmitReviewResult(null, "invalid_body", "Review text must be between 10 and 4000 characters.");
        }

        var asset = await context.ProductAssets
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ProductAssetId == request.ProductAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (asset is null)
        {
            return new SubmitReviewResult(null, "asset_not_found", "The product asset does not exist.");
        }

        var hasOwnership = await context.OwnershipPeriods
            .AnyAsync(period => period.ProductAssetId == asset.ProductAssetId && period.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (!hasOwnership)
        {
            return new SubmitReviewResult(
                null,
                "ownership_required",
                "A verified review requires an ownership record for this product asset.");
        }

        var duplicate = await context.Reviews
            .AnyAsync(review => review.ProductAssetId == asset.ProductAssetId && review.AuthorUserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (duplicate)
        {
            return new SubmitReviewResult(null, "duplicate_review", "You have already reviewed this product asset.");
        }

        var review = new Review
        {
            ProductId = asset.ProductId,
            ProductAssetId = asset.ProductAssetId,
            AuthorUserId = userId,
            Rating = request.Rating,
            Title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim(),
            Body = body,
            IsVerifiedOwnership = true,
            CreatedAt = timeProvider.GetUtcNow()
        };

        context.Reviews.Add(review);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var displayName = await context.Users
            .AsNoTracking()
            .Where(user => user.UserId == userId)
            .Select(user => user.DisplayName)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false) ?? "TechWise member";

        return new SubmitReviewResult(
            new ReviewView(review.ReviewId, displayName, review.Rating, review.Title, review.Body, true, review.CreatedAt),
            null,
            null);
    }

    public async Task<IReadOnlyList<ReviewView>> GetReviewsAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        return await context.Reviews
            .AsNoTracking()
            .Where(review => review.ProductId == productId)
            .OrderByDescending(review => review.CreatedAt)
            .Select(review => new ReviewView(
                review.ReviewId,
                review.Author != null ? review.Author.DisplayName : "TechWise member",
                review.Rating,
                review.Title,
                review.Body,
                review.IsVerifiedOwnership,
                review.CreatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Customer-readable label for a stored acquisition channel code.</summary>
    private static string AcquisitionChannelLabel(string code) => code switch
    {
        AcquisitionChannelCodes.Platform => "Platform acquisition",
        AcquisitionChannelCodes.LegacyDirectPurchase => "TechWise direct purchase",
        AcquisitionChannelCodes.SelfRegistered => "Self-registered",
        _ => "Recorded acquisition"
    };
}
