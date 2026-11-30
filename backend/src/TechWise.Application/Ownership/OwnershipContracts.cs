namespace TechWise.Application.Ownership;

public sealed record AssetSummary(
    Guid ProductAssetId,
    Guid ProductId,
    string ProductName,
    string Brand,
    string ModelNumber,
    string ConditionGrade,
    string StatusCode,
    DateTimeOffset FirstAcquiredAt,
    DateTimeOffset OwnedSince,
    string? ActiveListingStatus);

public sealed record AssetDetail(
    Guid ProductAssetId,
    Guid ProductId,
    string ProductName,
    string Brand,
    string ModelNumber,
    string? Description,
    decimal? ReferencePrice,
    string CurrencyCode,
    string ConditionGrade,
    string StatusCode,
    DateTimeOffset FirstAcquiredAt,
    DateTimeOffset OwnedSince,
    int OwnershipPeriodCount,
    bool HasOpenBlockingCondition,
    string? ActiveListingStatus,
    IReadOnlyList<OwnershipPeriodView> OwnershipHistory,
    Guid? ActiveListingId = null,
    string? IdentifierType = null,
    string? IdentifierValue = null,
    string? OriginChannel = null,
    DateTimeOffset? OriginPurchasedAt = null,
    string? ConditionClaimGrade = null,
    string? ConditionClaimStatement = null,
    DateTimeOffset? ConditionClaimedAt = null,
    DateTimeOffset? ConditionAssessedAt = null,
    string? ConditionAssessmentDetail = null,
    IReadOnlyList<AssetPriceView>? PriceHistory = null);

/// <summary>A persisted price point for the asset's own listings. Owner-only view.</summary>
public sealed record AssetPriceView(
    string PriceTypeCode,
    decimal Amount,
    string CurrencyCode,
    string? SourceReference,
    DateTimeOffset RecordedAt);

/// <summary>
/// An ownership period as seen by a requester. Periods belonging to someone else are masked: no
/// user identifier and no personal data are exposed (BR-08, NFR-SEC-05).
/// </summary>
public sealed record OwnershipPeriodView(
    string Holder,
    bool IsRequester,
    DateTimeOffset PeriodStartAt,
    DateTimeOffset? PeriodEndAt,
    string StatusCode);

/// <summary>One lifecycle event. <see cref="IsMasked"/> marks events whose actor is not disclosed.</summary>
public sealed record LifecycleEvent(
    string EventType,
    string Title,
    string? Detail,
    DateTimeOffset OccurredAt,
    bool IsMasked);

public sealed record UsageEntry(
    Guid UsageRecordId,
    string MetricCode,
    decimal? Value,
    string? UnitCode,
    string? Notes,
    DateTimeOffset RecordedAt);

public sealed record AddUsageRequest(string MetricCode, decimal? Value, string? UnitCode, string? Notes);

public sealed record RegisterAssetRequest(Guid ProductId, string? IdentifierTypeCode, string? IdentifierValue);

public sealed record RegisterAssetResult(AssetSummary? Asset, string? ErrorCode, string? Message);

public sealed record AssetAccessResult(AssetDetail? Asset, bool Exists, bool Forbidden);

public sealed record TimelineAccessResult(IReadOnlyList<LifecycleEvent>? Events, bool Exists, bool Forbidden);

public sealed record UsageAccessResult(IReadOnlyList<UsageEntry>? Entries, bool Exists, bool Forbidden);

public sealed record ReviewView(
    Guid ReviewId,
    string AuthorDisplayName,
    int Rating,
    string? Title,
    string Body,
    bool IsVerifiedOwnership,
    DateTimeOffset CreatedAt);

public sealed record SubmitReviewRequest(
    Guid ProductAssetId,
    int Rating,
    string? Title,
    string Body);

public sealed record SubmitReviewResult(ReviewView? Review, string? ErrorCode, string? Message);

/// <summary>
/// Ownership and lifecycle operations. Ownership is derived from the open ownership period; no
/// owner column exists on the product asset (LP-05, BR-06).
/// </summary>
public interface IOwnershipService
{
    Task<IReadOnlyList<AssetSummary>> GetMyAssetsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<AssetAccessResult> GetAssetAsync(Guid assetId, Guid userId, bool isAdministrator, CancellationToken cancellationToken = default);

    Task<TimelineAccessResult> GetTimelineAsync(Guid assetId, Guid userId, bool isAdministrator, CancellationToken cancellationToken = default);

    Task<UsageAccessResult> GetUsageAsync(Guid assetId, Guid userId, bool isAdministrator, CancellationToken cancellationToken = default);

    Task<UsageEntry?> AddUsageAsync(Guid assetId, Guid userId, AddUsageRequest request, CancellationToken cancellationToken = default);

    Task<RegisterAssetResult> RegisterAssetAsync(Guid userId, RegisterAssetRequest request, CancellationToken cancellationToken = default);

    Task<SubmitReviewResult> SubmitReviewAsync(Guid userId, SubmitReviewRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReviewView>> GetReviewsAsync(Guid productId, CancellationToken cancellationToken = default);
}
