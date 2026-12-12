namespace TechWise.Domain.Entities;

/// <summary>
/// RL-19 EvidenceRequirement — category-scoped evidence rule.
/// <para>
/// The category evidence matrix itself is deferred (UD-05 / D-02). This relation stores whatever
/// requirements exist; it invents no policy of its own.
/// </para>
/// </summary>
public class EvidenceRequirement
{
    public Guid EvidenceRequirementId { get; set; } = Guid.CreateVersion7();
    public Guid PrimaryCategoryId { get; set; }
    public string PurposeCode { get; set; } = EvidencePurposeCodes.ListingEligibility;
    public string EvidenceTypeCode { get; set; } = EvidenceTypeCodes.Other;
    public string PolicyReference { get; set; } = string.Empty;
    public bool IsMandatory { get; set; } = true;
    public string? Description { get; set; }

    public Category? PrimaryCategory { get; set; }
    public ICollection<SubmissionRequirementLink> SubmissionLinks { get; set; } = [];
}

/// <summary>RL-20 EvidenceSubmission — a seller's submission. Submission is not eligibility (BR-11).</summary>
public class EvidenceSubmission
{
    public Guid EvidenceSubmissionId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid? ResaleListingId { get; set; }
    public Guid SubmittedByUserId { get; set; }
    public string PurposeCode { get; set; } = EvidencePurposeCodes.ListingEligibility;
    public string ReviewStatusCode { get; set; } = "Submitted";
    public string? Note { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public ResaleListing? ResaleListing { get; set; }
    public User? SubmittedBy { get; set; }
    public ICollection<EvidenceItem> Items { get; set; } = [];
    public ICollection<EvidenceAssessment> Assessments { get; set; } = [];
    public ICollection<SubmissionRequirementLink> RequirementLinks { get; set; } = [];
    public ICollection<FactEvidenceLink> FactLinks { get; set; } = [];
    public ICollection<ValidationEvidenceLink> ValidationLinks { get; set; } = [];
}

/// <summary>RL-21 EvidenceItem — one file/document inside a submission.</summary>
public class EvidenceItem
{
    public Guid EvidenceItemId { get; set; } = Guid.CreateVersion7();
    public Guid EvidenceSubmissionId { get; set; }
    public string EvidenceTypeCode { get; set; } = EvidenceTypeCodes.Other;
    public string FileName { get; set; } = string.Empty;
    public string? ContentType { get; set; }
    public long SizeBytes { get; set; }

    /// <summary>
    /// Opaque storage reference. File bytes are not stored in the relational database; no upload
    /// provider is configured in this phase, so this records the declared reference only.
    /// </summary>
    public string StorageReference { get; set; } = string.Empty;

    /// <summary>Bytes as they arrived. Lets a reviewer compare the stored size with the original.</summary>
    public long? OriginalSizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public DateTimeOffset UploadedAt { get; set; }

    public EvidenceSubmission? EvidenceSubmission { get; set; }
}

/// <summary>
/// File bytes stored inside the local demo database. Metadata stays on
/// <see cref="EvidenceItem"/> so listing queries never load the binary payload.
/// </summary>
public class EvidenceBlob
{
    public Guid EvidenceBlobId { get; set; } = Guid.CreateVersion7();

    /// <summary>Opaque <c>db://evidence/{id}</c> reference recorded on the evidence item.</summary>
    public string StorageReference { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;

    /// <summary>Bytes received from the client, before the server re-encoded an image.</summary>
    public long OriginalSizeBytes { get; set; }

    /// <summary>Bytes actually stored.</summary>
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public byte[] Content { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>RL-22 EvidenceAssessment — platform assessment. Separate from submission and condition.</summary>
public class EvidenceAssessment
{
    public Guid EvidenceAssessmentId { get; set; } = Guid.CreateVersion7();
    public Guid EvidenceSubmissionId { get; set; }
    public Guid? AssessedByUserId { get; set; }
    public string OutcomeCode { get; set; } = EvidenceAssessmentOutcomeCodes.Insufficient;
    public string ConfidenceLevelCode { get; set; } = ConfidenceLevelCodes.Unknown;
    public string? Detail { get; set; }
    public bool IsSuperseded { get; set; }
    public DateTimeOffset AssessedAt { get; set; }

    public EvidenceSubmission? EvidenceSubmission { get; set; }
    public User? AssessedBy { get; set; }
}

/// <summary>RL-23 ConditionClaim — seller-reported condition. Not a platform assessment (BR-09).</summary>
public class ConditionClaim
{
    public Guid ConditionClaimId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid ClaimedByUserId { get; set; }
    public string ClaimedGradeCode { get; set; } = ConditionGradeCodes.NotAssessed;
    public string? Statement { get; set; }
    public DateTimeOffset ClaimedAt { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public User? ClaimedBy { get; set; }
}

/// <summary>RL-24 ConditionAssessment — platform-assessed condition.</summary>
public class ConditionAssessment
{
    public Guid ConditionAssessmentId { get; set; } = Guid.CreateVersion7();
    public Guid ProductAssetId { get; set; }
    public Guid? AssessedByUserId { get; set; }
    public string GradeCode { get; set; } = ConditionGradeCodes.NotAssessed;
    public string? Detail { get; set; }
    public bool IsSuperseded { get; set; }
    public DateTimeOffset AssessedAt { get; set; }

    public ProductAsset? ProductAsset { get; set; }
    public User? AssessedBy { get; set; }
}

/// <summary>RL-47 SubmissionRequirementLink — which requirement a submission addresses.</summary>
public class SubmissionRequirementLink
{
    public Guid EvidenceSubmissionId { get; set; }
    public Guid EvidenceRequirementId { get; set; }

    public EvidenceSubmission? EvidenceSubmission { get; set; }
    public EvidenceRequirement? EvidenceRequirement { get; set; }
}
