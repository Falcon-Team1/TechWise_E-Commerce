namespace TechWise.Domain.Entities;

/// <summary>
/// RL-28 ResaleListing — a second-life listing for a specific product asset.
/// <para>
/// Listing state is not ownership transfer, and <c>Sold</c> does not prove payment or delivery
/// (LP-08, BR-14, OD-14).
/// </para>
/// </summary>
public class ResaleListing
{
    public Guid ResaleListingId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid SellerUserId { get; set; }
    public string StatusCode { get; set; } = ListingStatusCodes.Draft;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal AskingPrice { get; set; }
    public string CurrencyCode { get; set; } = "EGP";

    /// <summary>Seller-declared condition. Never presented as a platform assessment (BR-09).</summary>
    public string SellerConditionGradeCode { get; set; } = ConditionGradeCodes.NotAssessed;

    /// <summary>
    /// Seller-declared packaging state. Consumption-sensitive categories accept only
    /// <see cref="SealConditionCodes.Unopened"/>.
    /// </summary>
    public string SealConditionCode { get; set; } = SealConditionCodes.NotApplicable;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public byte[]? RowVersion { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public User? Seller { get; set; }
    public ICollection<ListingStatusEvent> StatusEvents { get; set; } = [];
    public ICollection<ListingEligibilityAssessment> EligibilityAssessments { get; set; } = [];
    public ICollection<PriceRecord> PriceRecords { get; set; } = [];
    public ICollection<EvidenceSubmission> EvidenceSubmissions { get; set; } = [];
    public ICollection<ListingPhoto> Photos { get; set; } = [];
}

/// <summary>
/// A seller-selected public photo for one listing. Public only when the listing is live; private
/// evidence and ownership documents are never stored here. Bytes live in the local demo database
/// and were re-encoded by the server to remove metadata and bound the size.
/// </summary>
public class ListingPhoto
{
    public Guid ListingPhotoId { get; set; } = Guid.CreateVersion7();
    public Guid ResaleListingId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "image/jpeg";
    public long OriginalSizeBytes { get; set; }
    public long SizeBytes { get; set; }
    public int PixelWidth { get; set; }
    public int PixelHeight { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public byte[] Content { get; set; } = [];

    public ResaleListing? ResaleListing { get; set; }
}

/// <summary>RL-29 ListingStatusEvent — append-only listing state history.</summary>
public class ListingStatusEvent
{
    public Guid ListingStatusEventId { get; set; } = Guid.CreateVersion7();
    public Guid ResaleListingId { get; set; }
    public string FromStatusCode { get; set; } = string.Empty;
    public string ToStatusCode { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public Guid? ActorUserId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    public ResaleListing? ResaleListing { get; set; }
    public User? Actor { get; set; }
}

/// <summary>
/// RL-30 ListingEligibilityAssessment — the platform's determination. Assessments are append-only
/// and superseding assessments are retained (LP-12).
/// </summary>
public class ListingEligibilityAssessment
{
    public Guid ListingEligibilityAssessmentId { get; set; } = Guid.CreateVersion7();
    public Guid ResaleListingId { get; set; }
    public Guid ProductAssetId { get; set; }
    public string OutcomeCode { get; set; } = EligibilityOutcomeCodes.Unknown;
    public string? Detail { get; set; }
    public bool IsSuperseded { get; set; }
    public Guid? AssessedByUserId { get; set; }
    public DateTimeOffset AssessedAt { get; set; }

    public ResaleListing? ResaleListing { get; set; }
    public ProductAsset? ProductAsset { get; set; }
    public User? AssessedBy { get; set; }
    public ICollection<EligibilityEvidenceBasis> EvidenceBasis { get; set; } = [];
    public ICollection<EligibilityOwnershipBasis> OwnershipBasis { get; set; } = [];
    public ICollection<EligibilityConditionBasis> ConditionBasis { get; set; } = [];
}

/// <summary>RL-31 BlockingCondition — dispute or condition that blocks a listing or asset.</summary>
public class BlockingCondition
{
    public Guid BlockingConditionId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid? ResaleListingId { get; set; }
    public string ConditionTypeCode { get; set; } = "Dispute";
    public string Description { get; set; } = string.Empty;
    public bool IsBlocking { get; set; } = true;
    public DateTimeOffset RaisedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public Guid? RaisedByUserId { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public ResaleListing? ResaleListing { get; set; }
    public User? RaisedBy { get; set; }
}

/// <summary>RL-32 PriceRecord — asking, market-reference, or historical price. Not interchangeable.</summary>
public class PriceRecord
{
    public Guid PriceRecordId { get; set; } = Guid.CreateVersion7();
    public Guid? ResaleListingId { get; set; }
    public Guid? ProductId { get; set; }
    public string PriceTypeCode { get; set; } = PriceRecordTypeCodes.Asking;
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "EGP";
    public string? SourceReference { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    public ResaleListing? ResaleListing { get; set; }
    public Product? Product { get; set; }
}

/// <summary>RL-48 EligibilityEvidenceBasis — the evidence an eligibility outcome relied on.</summary>
public class EligibilityEvidenceBasis
{
    public Guid ListingEligibilityAssessmentId { get; set; }
    public Guid EvidenceAssessmentId { get; set; }

    public ListingEligibilityAssessment? ListingEligibilityAssessment { get; set; }
    public EvidenceAssessment? EvidenceAssessment { get; set; }
}

/// <summary>RL-49 EligibilityOwnershipBasis — the ownership validation an outcome relied on.</summary>
public class EligibilityOwnershipBasis
{
    public Guid ListingEligibilityAssessmentId { get; set; }
    public Guid OwnershipValidationId { get; set; }

    public ListingEligibilityAssessment? ListingEligibilityAssessment { get; set; }
    public OwnershipValidation? OwnershipValidation { get; set; }
}

/// <summary>RL-50 EligibilityConditionBasis — the condition assessment an outcome relied on.</summary>
public class EligibilityConditionBasis
{
    public Guid ListingEligibilityAssessmentId { get; set; }
    public Guid ConditionAssessmentId { get; set; }

    public ListingEligibilityAssessment? ListingEligibilityAssessment { get; set; }
    public ConditionAssessment? ConditionAssessment { get; set; }
}
