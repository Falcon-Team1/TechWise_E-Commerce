namespace TechWise.Domain.Entities;

/// <summary>
/// RL-14 ProductAsset — one physical device with a stable platform identity.
/// <para>
/// There is no owner column (LP-05, BR-06). Current ownership is derived from the open
/// <see cref="OwnershipPeriod"/>. <see cref="FirstAcquiredAt"/> is immutable and is never reset on
/// resale (LP-03, BR-05).
/// </para>
/// </summary>
public class ProductAsset
{
    public Guid ProductAssetId { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }
    public string StatusCode { get; set; } = AssetStatusCodeCodes.Registered;

    /// <summary>Set once when the asset first enters the platform. Never reassigned.</summary>
    public DateTimeOffset FirstAcquiredAt { get; set; }
    public DateTimeOffset RegisteredAt { get; set; }

    /// <summary>Current platform-assessed condition grade (CV-04), or <c>Unknown</c>.</summary>
    public string ConditionGradeCode { get; set; } = ConditionGradeCodes.Unknown;

    public byte[]? RowVersion { get; set; }

    public Product? Product { get; set; }
    public ICollection<OwnershipPeriod> OwnershipPeriods { get; set; } = [];
    public ICollection<ProductAssetIdentifier> Identifiers { get; set; } = [];
    public ICollection<UsageRecord> UsageRecords { get; set; } = [];
    public ICollection<ResaleListing> Listings { get; set; } = [];
    public ICollection<BlockingCondition> BlockingConditions { get; set; } = [];
    public ICollection<OwnershipValidation> Validations { get; set; } = [];
    public ICollection<ConditionClaim> ConditionClaims { get; set; } = [];
    public ICollection<ConditionAssessment> ConditionAssessments { get; set; } = [];
    public ICollection<Review> Reviews { get; set; } = [];
}

/// <summary>RL-43 ProductAssetIdentifier — external serial/IMEI identifier. Access controlled.</summary>
public class ProductAssetIdentifier
{
    public Guid ProductAssetIdentifierId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public string IdentifierTypeCode { get; set; } = string.Empty;
    public string IdentifierValue { get; set; } = string.Empty;
    public DateTimeOffset RecordedAt { get; set; }

    public ProductAsset? ProductAsset { get; set; }
}

/// <summary>RL-15 Purchase — acquisition event. Not ownership (LP-04).</summary>
public class Purchase
{
    public Guid PurchaseId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid PurchaserUserId { get; set; }
    public string AcquisitionChannelCode { get; set; } = string.Empty;
    public string? ExternalOrderReference { get; set; }
    public decimal? Amount { get; set; }
    public string CurrencyCode { get; set; } = "EGP";
    public DateTimeOffset PurchasedAt { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public User? Purchaser { get; set; }
    public ICollection<OwnershipPeriod> OwnershipPeriods { get; set; } = [];
}

/// <summary>
/// RL-16 OwnershipPeriod — time-bounded relationship between a user and an asset.
/// <para>
/// A period is opened at acquisition or by an <see cref="OwnershipTransfer"/> and closed by the
/// next transfer. Periods are never deleted (LP-05, BR-07).
/// </para>
/// </summary>
public class OwnershipPeriod
{
    public Guid OwnershipPeriodId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset PeriodStartAt { get; set; }
    public DateTimeOffset? PeriodEndAt { get; set; }
    public string StatusCode { get; set; } = OwnershipPeriodStatusCodes.Active;
    public Guid? OriginatingPurchaseId { get; set; }

    /// <summary>
    /// Set when this period was opened by a transfer. Unique, which enforces the 1:1 inverse
    /// relationship between a transfer and the period it opens.
    /// </summary>
    public Guid? OpeningTransferId { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public User? User { get; set; }
    public Purchase? OriginatingPurchase { get; set; }
    public OwnershipTransfer? OpeningTransfer { get; set; }
    public ICollection<OwnershipValidation> Validations { get; set; } = [];
}

/// <summary>
/// RL-17 OwnershipTransfer — closes one period and opens the next. A transfer is not a payment
/// (BR-14) and does not create a new product asset (BR-05).
/// </summary>
public class OwnershipTransfer
{
    public Guid OwnershipTransferId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid PriorOwnershipPeriodId { get; set; }
    public Guid NewOwnerUserId { get; set; }
    public DateTimeOffset TransferredAt { get; set; }
    public string StatusCode { get; set; } = TransferStatusCodes.Completed;
    public Guid? ResaleListingId { get; set; }
    public string? Notes { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public OwnershipPeriod? PriorOwnershipPeriod { get; set; }
    public OwnershipPeriod? OpenedPeriod { get; set; }
    public User? NewOwner { get; set; }
}

/// <summary>RL-18 OwnershipValidation — platform validation of an ownership claim.</summary>
public class OwnershipValidation
{
    public Guid OwnershipValidationId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid? OwnershipPeriodId { get; set; }
    public Guid? ValidatedByUserId { get; set; }
    public string OutcomeCode { get; set; } = EligibilityOutcomeCodes.Unknown;
    public string? Detail { get; set; }
    public DateTimeOffset ValidatedAt { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public OwnershipPeriod? OwnershipPeriod { get; set; }
    public User? ValidatedBy { get; set; }
    public ICollection<ValidationEvidenceLink> EvidenceLinks { get; set; } = [];
}

/// <summary>RL-40 UsageRecord — one usage observation for an asset.</summary>
public class UsageRecord
{
    public Guid UsageRecordId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public string UsageMetricCode { get; set; } = string.Empty;
    public decimal? Value { get; set; }
    public string? UnitCode { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public Guid? RecordedByUserId { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public User? RecordedBy { get; set; }
}

/// <summary>RL-46 ValidationEvidenceLink — evidence supporting an ownership validation.</summary>
public class ValidationEvidenceLink
{
    public Guid OwnershipValidationId { get; set; }
    public Guid EvidenceSubmissionId { get; set; }

    public OwnershipValidation? OwnershipValidation { get; set; }
    public EvidenceSubmission? EvidenceSubmission { get; set; }
}
