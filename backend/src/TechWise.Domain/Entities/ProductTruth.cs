namespace TechWise.Domain.Entities;

/// <summary>RL-12 ProductSource — provenance of a fact or compatibility assertion.</summary>
public class ProductSource
{
    public Guid ProductSourceId { get; set; } = Guid.CreateVersion7();
    public string SourceTypeCode { get; set; } = string.Empty;
    public string SourceReference { get; set; } = string.Empty;
    public string? PublisherName { get; set; }
    public DateTimeOffset RetrievedAt { get; set; }
    public string? Url { get; set; }
}

/// <summary>
/// RL-11 ProductFact — one fact assertion with explicit provenance (LP-06, BR-09).
/// <para>
/// Seller-reported claims, platform-verified facts, and AI-produced text are distinguishable by
/// <see cref="ProducerTypeCode"/> and <see cref="VerificationStatusCode"/> and are never merged
/// into a single unqualified value.
/// </para>
/// </summary>
public class ProductFact
{
    public Guid ProductFactId { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }
    public Guid? AttributeDefinitionId { get; set; }

    /// <summary>Human-readable fact name when no catalogue attribute exists.</summary>
    public string FactName { get; set; } = string.Empty;

    public string? TextValue { get; set; }
    public decimal? NumericValue { get; set; }
    public bool? BooleanValue { get; set; }

    /// <summary>
    /// Canonical, case-insensitive matching key derived from <see cref="TextValue"/> or
    /// <see cref="BooleanValue"/>. It is a lookup aid only: the recorded value above remains the
    /// value shown to the user, so normalisation never rewrites product truth.
    /// </summary>
    public string? NormalizedValue { get; set; }

    public string? UnitCode { get; set; }

    public string ProducerTypeCode { get; set; } = ProducerTypeCodes.Unknown;
    public Guid? PrimarySourceId { get; set; }
    public string ConfidenceLevelCode { get; set; } = ConfidenceLevelCodes.Unknown;
    public string VerificationStatusCode { get; set; } = VerificationStatusCodes.Unverified;

    /// <summary>A fact with no attributable source is flagged, never silently trusted (BR-12).</summary>
    public bool IsUnsourced { get; set; }
    public bool IsSuperseded { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    public Product? Product { get; set; }
    public AttributeDefinition? AttributeDefinition { get; set; }
    public ProductSource? PrimarySource { get; set; }
    public ICollection<InformationConflict> ConflictsAsFactA { get; set; } = [];
    public ICollection<InformationConflict> ConflictsAsFactB { get; set; } = [];
    public ICollection<FactEvidenceLink> EvidenceLinks { get; set; } = [];
}

/// <summary>
/// RL-13 InformationConflict — two facts that disagree. Both sides are retained (LP-12).
/// </summary>
public class InformationConflict
{
    public Guid InformationConflictId { get; set; } = Guid.CreateVersion7();
    public Guid ProductFactAId { get; set; }
    public Guid ProductFactBId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? ResolutionStatusCode { get; set; }
    public DateTimeOffset DetectedAt { get; set; }

    public ProductFact? ProductFactA { get; set; }
    public ProductFact? ProductFactB { get; set; }
}

/// <summary>
/// Review — verified owner review of a product.
/// <para>
/// The logical design package does not define a review relation, but the implementation
/// specification requires ownership-gated review storage (implementation/04 product-reviews,
/// implementation/05 review intelligence). This relation is the minimal storage that requirement
/// needs: it records the rating and text against the product and the verified product asset, and
/// is never treated as a product fact (BR-01, BR-15).
/// </para>
/// </summary>
public class Review
{
    public Guid ReviewId { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }

    /// <summary>The purchased asset that qualifies the review. Required for a verified review.</summary>
    public Guid? ProductAssetId { get; set; }

    public Guid AuthorUserId { get; set; }
    public int Rating { get; set; }
    public string? Title { get; set; }
    public string Body { get; set; } = string.Empty;
    public bool IsVerifiedOwnership { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Product? Product { get; set; }
    public ProductAsset? ProductAsset { get; set; }
    public User? Author { get; set; }
}

/// <summary>RL-45 FactEvidenceLink — evidence supporting a fact.</summary>
public class FactEvidenceLink
{
    public Guid ProductFactId { get; set; }
    public Guid EvidenceSubmissionId { get; set; }

    public ProductFact? ProductFact { get; set; }
    public EvidenceSubmission? EvidenceSubmission { get; set; }
}
