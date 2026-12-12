using TechWise.Application.Catalog;

namespace TechWise.Application.Marketplace;

/// <summary>
/// Marketplace card data. The trust fields stay separate: the seller grade is a claim, the platform
/// grade is an assessment, and the eligibility outcome is a deterministic decision.
/// </summary>
public sealed record ListingSummary(
    Guid ResaleListingId,
    Guid ProductAssetId,
    string ProductName,
    string Brand,
    string? Title,
    decimal AskingPrice,
    string CurrencyCode,
    string StatusCode,
    string SellerConditionGrade,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PublishedAt,
    IReadOnlyList<ProductImageSummary> Images,
    string CategoryCode = "",
    string? PlatformConditionGrade = null,
    string? EligibilityOutcome = null,
    bool HasAcceptedEvidence = false);

/// <summary>
/// Buyer-facing trust view. The three tiers stay distinct: what the seller claimed, what evidence
/// was submitted, and what the platform assessed.
/// </summary>
public sealed record ListingDetail(
    Guid ResaleListingId,
    Guid ProductAssetId,
    Guid ProductId,
    string ProductName,
    string Brand,
    string? Title,
    string? Description,
    decimal AskingPrice,
    string CurrencyCode,
    string StatusCode,
    string SellerConditionGrade,
    string? PlatformConditionGrade,
    string SellerDisplayName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PublishedAt,
    string? EligibilityOutcome,
    DateTimeOffset? EligibilityAssessedAt,
    IReadOnlyList<EvidenceSummary> Evidence,
    IReadOnlyList<ListingStatusView> StatusHistory,
    bool IsOwnedByRequester,
    bool IsPurchasable,
    IReadOnlyList<ProductImageSummary> Images,
    string CategoryCode = "",
    string ProductModelNumber = "",
    string? SellerConditionStatement = null,
    DateTimeOffset? SellerConditionClaimedAt = null,
    DateTimeOffset? PlatformConditionAssessedAt = null,
    string? PlatformConditionDetail = null,
    string? EligibilityDetail = null,
    int EligibilityOwnershipBasisCount = 0,
    int EligibilityEvidenceBasisCount = 0,
    string? EligibilityConditionGrade = null,
    IReadOnlyList<PriceHistoryView>? PriceHistory = null,
    AssetLifecycleView? AssetLifecycle = null,
    bool HasOpenBlockingCondition = false,
    IReadOnlyList<BlockingConditionView>? BlockingConditions = null,
    string? SealConditionCode = null,
    bool ResaleAllowed = true,
    bool RequiresSealedItem = false,
    IReadOnlyList<CategoryEvidenceChecklistItem>? CategoryEvidenceChecklist = null,
    IReadOnlyList<ListingPhotoSummary>? Photos = null);

/// <summary>
/// A seller-selected public photo. <see cref="Url"/> points at the access-controlled endpoint; the
/// bytes are never embedded in the listing JSON.
/// </summary>
public sealed record ListingPhotoSummary(
    Guid ListingPhotoId,
    Guid ResaleListingId,
    string FileName,
    string ContentType,
    long OriginalSizeBytes,
    long SizeBytes,
    int PixelWidth,
    int PixelHeight,
    int DisplayOrder,
    DateTimeOffset CreatedAt,
    string Url);

public sealed record ListingPhotoContent(Stream Content, string ContentType, string FileName, long SizeBytes);

public sealed record ListingPhotoResult(ListingPhotoSummary? Photo, string? ErrorCode, string? Message);

/// <summary>Seller-selected public photos and access-controlled reads.</summary>
public interface IListingPhotoService
{
    Task<ListingPhotoResult> AddAsync(
        Guid sellerId,
        Guid listingId,
        TechWise.Application.Evidence.EvidenceUpload upload,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ListingPhotoSummary>> ListAsync(
        Guid listingId,
        Guid? viewerId,
        bool isReviewer,
        CancellationToken cancellationToken = default);

    Task<ListingPhotoContent?> OpenAsync(
        Guid listingId,
        Guid photoId,
        Guid? viewerId,
        bool isReviewer,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Reviewer-facing evidence checklist derived from the product's category capabilities. It states
/// what the category requires and whether the listing currently satisfies each item.
/// </summary>
public sealed record CategoryEvidenceChecklistItem(
    string EvidenceTypeCode,
    string Label,
    bool IsMandatory,
    bool IsSatisfied);

public sealed record EvidenceSummary(
    Guid EvidenceSubmissionId,
    string PurposeCode,
    string ReviewStatusCode,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<string> ItemTypes,
    string? AssessmentOutcome,
    string? AssessmentDetail,
    bool IsAssessed,
    IReadOnlyList<Guid>? ItemIds = null,
    long? OriginalSizeBytes = null,
    long? StoredSizeBytes = null);

public sealed record ListingStatusView(string From, string To, string? Reason, DateTimeOffset OccurredAt);

/// <summary>One persisted price point. Asking, market reference, and historical prices are not interchangeable.</summary>
public sealed record PriceHistoryView(
    string PriceTypeCode,
    decimal Amount,
    string CurrencyCode,
    string? SourceReference,
    DateTimeOffset RecordedAt);

/// <summary>Stable asset context for a listing. Prior owners' identities are never included.</summary>
public sealed record AssetLifecycleView(
    string? IdentifierType,
    string? IdentifierMasked,
    DateTimeOffset FirstAcquiredAt,
    string? OriginChannel,
    DateTimeOffset? OriginPurchasedAt,
    int OwnershipPeriodCount,
    string? AssetStatusCode);

public sealed record CreateListingRequest(
    Guid ProductAssetId,
    string Title,
    string? Description,
    decimal AskingPrice,
    string? SellerConditionGradeCode = null,
    string? ConditionStatement = null,
    string? IdentifierTypeCode = null,
    string? IdentifierValue = null,
    string? SealConditionCode = null);

public sealed record UpdateListingPriceRequest(decimal AskingPrice);

public sealed record SubmitEvidenceRequest(
    string EvidenceTypeCode,
    string FileName,
    string? ContentType,
    long SizeBytes,
    string StorageReference,
    string? Note,
    string? Sha256 = null,
    long? OriginalSizeBytes = null);

/// <summary>Reviewer decision on one evidence submission. The outcome is recorded, never inferred.</summary>
public sealed record EvidenceAssessmentRequest(string OutcomeCode, string? Detail);

/// <summary>Reviewer condition assessment. This is a platform record, not a seller claim.</summary>
public sealed record ConditionAssessmentRequest(string GradeCode, string? Detail);

public sealed record ConditionAssessmentView(
    Guid ProductAssetId,
    string GradeCode,
    string? Detail,
    DateTimeOffset AssessedAt,
    string AssessedBy);

public sealed record BlockingConditionRequest(string ConditionTypeCode, string Description);

public sealed record BlockingConditionView(
    Guid BlockingConditionId,
    Guid ProductAssetId,
    Guid? ResaleListingId,
    string ConditionTypeCode,
    string Description,
    bool IsBlocking,
    DateTimeOffset RaisedAt,
    DateTimeOffset? ResolvedAt);

/// <summary>One listing awaiting reviewer action, with the evidence counts a reviewer needs.</summary>
public sealed record ReviewQueueItem(
    ListingSummary Listing,
    int EvidenceCount,
    int AssessedCount,
    string? LatestEligibilityOutcome,
    DateTimeOffset LastUpdatedAt);

/// <summary>An evidence file reference, never a filesystem path.</summary>
public sealed record EvidenceFileReference(
    Guid EvidenceItemId,
    string StorageReference,
    string FileName,
    string ContentType,
    long SizeBytes,
    string? Sha256);

public sealed record EvidenceFileAccessResult(EvidenceFileReference? File, string? ErrorCode);

public sealed record ListingActionResult(
    ListingSummary? Listing,
    string? ErrorCode,
    string? Message);

public sealed record TransferListingRequest(Guid PurchaseOrderId);

public sealed record EligibilityResult(
    Guid ResaleListingId,
    string Outcome,
    IReadOnlyList<string> SatisfiedRequirements,
    IReadOnlyList<string> UnmetRequirements,
    string Detail,
    DateTimeOffset AssessedAt);

public sealed record TransferResult(
    Guid ResaleListingId,
    Guid ProductAssetId,
    Guid PreviousOwnershipPeriodId,
    Guid NewOwnershipPeriodId,
    Guid OwnershipTransferId,
    string ListingStatus,
    DateTimeOffset TransferredAt,
    string Notice);

/// <summary>Minimal authoritative listing state required by the commerce checkout flow.</summary>
public sealed record ListingCheckoutInfo(
    Guid ResaleListingId,
    Guid ProductAssetId,
    Guid ProductId,
    Guid SellerUserId,
    string ProductName,
    string StatusCode,
    decimal AskingPrice,
    string CurrencyCode);

/// <summary>
/// Second-life marketplace operations. Listing state is not ownership transfer, and a completed
/// transfer records no payment: no escrow or payment provider is implemented (OD-07, UD-08).
/// </summary>
public interface IMarketplaceService
{
    Task<IReadOnlyList<ListingSummary>> GetMarketAsync(string? categoryCode, decimal? maxPrice, CancellationToken cancellationToken = default);

    Task<ListingDetail?> GetListingAsync(
        Guid listingId,
        Guid? requesterId,
        bool canReview,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ListingSummary>> GetMyListingsAsync(Guid sellerId, CancellationToken cancellationToken = default);

    Task<ListingActionResult> CreateListingAsync(Guid sellerId, CreateListingRequest request, CancellationToken cancellationToken = default);

    Task<ListingActionResult> SubmitListingAsync(Guid sellerId, Guid listingId, CancellationToken cancellationToken = default);

    Task<ListingActionResult> PublishListingAsync(Guid sellerId, Guid listingId, CancellationToken cancellationToken = default);

    /// <summary>Changes the asking price and appends a new persisted asking-price record.</summary>
    Task<ListingActionResult> UpdatePriceAsync(Guid sellerId, Guid listingId, decimal askingPrice, CancellationToken cancellationToken = default);

    Task<EvidenceSummary?> SubmitEvidenceAsync(Guid sellerId, Guid listingId, SubmitEvidenceRequest request, CancellationToken cancellationToken = default);

    Task<EvidenceSummary?> AssessEvidenceAsync(
        Guid reviewerId,
        Guid listingId,
        Guid evidenceSubmissionId,
        EvidenceAssessmentRequest request,
        CancellationToken cancellationToken = default);

    Task<EligibilityResult?> AssessEligibilityAsync(Guid reviewerId, Guid listingId, CancellationToken cancellationToken = default);

    /// <summary>Records a platform condition assessment and updates the asset's current grade.</summary>
    Task<ConditionAssessmentView?> AssessConditionAsync(
        Guid reviewerId,
        Guid listingId,
        ConditionAssessmentRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Raises a blocking condition/dispute against a listing's asset.</summary>
    Task<BlockingConditionView?> RaiseBlockingConditionAsync(
        Guid reviewerId,
        Guid listingId,
        BlockingConditionRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Resolves a blocking condition. Other open conditions keep the asset blocked.</summary>
    Task<BlockingConditionView?> ResolveBlockingConditionAsync(
        Guid reviewerId,
        Guid blockingConditionId,
        CancellationToken cancellationToken = default);

    /// <summary>Returns checkout data only for a publicly available listing.</summary>
    Task<ListingCheckoutInfo?> GetCheckoutInfoAsync(
        Guid listingId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transfers ownership only when a paid order for this exact listing exists. The order state is
    /// validated again inside the transfer transaction.
    /// </summary>
    Task<TransferResult?> TransferOwnershipAsync(
        Guid buyerId,
        Guid listingId,
        Guid purchaseOrderId,
        CancellationToken cancellationToken = default);

    /// <summary>Listings that need a reviewer decision. Reviewer/Administrator only at the boundary.</summary>
    Task<IReadOnlyList<ReviewQueueItem>> GetReviewQueueAsync(CancellationToken cancellationToken = default);

    /// <summary>Resolves an evidence file for the seller who submitted it or a reviewer.</summary>
    Task<EvidenceFileAccessResult> GetEvidenceFileAsync(
        Guid listingId,
        Guid evidenceItemId,
        Guid requesterId,
        bool isReviewer,
        CancellationToken cancellationToken = default);
}
