namespace TechWise.Domain.Entities;

/// <summary>RL-33 DecisionCriterion — one scored criterion (for example price or performance).</summary>
public class DecisionCriterion
{
    public Guid DecisionCriterionId { get; set; } = Guid.CreateVersion7();
    public string CriterionCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Direction of preference. <c>lower_is_better</c> inverts normalisation so a lower raw value
    /// scores higher.
    /// </summary>
    public string DirectionCode { get; set; } = "higher_is_better";
    public int DisplayOrder { get; set; }

    public ICollection<CriterionWeight> Weights { get; set; } = [];
}

/// <summary>RL-35 ScoringRule — a named, versioned deterministic scoring definition.</summary>
public class ScoringRule
{
    public Guid ScoringRuleId { get; set; } = Guid.CreateVersion7();
    public string RuleCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ICollection<RuleVersion> Versions { get; set; } = [];
}

/// <summary>
/// RL-36 RuleVersion — one immutable version of a scoring rule. A decision result always records
/// the exact version that produced it.
/// </summary>
public class RuleVersion
{
    public Guid RuleVersionId { get; set; } = Guid.CreateVersion7();
    public Guid ScoringRuleId { get; set; }
    public string VersionLabel { get; set; } = string.Empty;
    public string? FormulaDescription { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }

    public ScoringRule? ScoringRule { get; set; }
    public ICollection<CriterionWeight> Weights { get; set; } = [];
    public ICollection<DecisionResult> Results { get; set; } = [];
}

/// <summary>RL-34 CriterionWeight — the weight of one criterion inside one rule version.</summary>
public class CriterionWeight
{
    public Guid RuleVersionId { get; set; }
    public Guid DecisionCriterionId { get; set; }
    public decimal Weight { get; set; }

    public RuleVersion? RuleVersion { get; set; }
    public DecisionCriterion? DecisionCriterion { get; set; }
}

/// <summary>RL-37 DecisionRequest — one scoring request with its candidate set and weights.</summary>
public class DecisionRequest
{
    public Guid DecisionRequestId { get; set; } = Guid.CreateVersion7();
    public Guid RequestedByUserId { get; set; }
    public string? IntentText { get; set; }
    public Guid? RuleVersionId { get; set; }
    public decimal? BudgetMaximum { get; set; }
    public string CurrencyCode { get; set; } = "EGP";
    public DateTimeOffset CreatedAt { get; set; }

    public User? RequestedBy { get; set; }
    public RuleVersion? RuleVersion { get; set; }
    public ICollection<DecisionRequestCandidateProduct> CandidateProducts { get; set; } = [];
    public ICollection<DecisionRequestCandidateAsset> CandidateAssets { get; set; } = [];
    public ICollection<DecisionResult> Results { get; set; } = [];
}

/// <summary>RL-52 DecisionRequestCandidateProduct — a candidate product in the request order.</summary>
public class DecisionRequestCandidateProduct
{
    public Guid DecisionRequestId { get; set; }
    public int CandidateSequence { get; set; }
    public Guid ProductId { get; set; }

    public DecisionRequest? DecisionRequest { get; set; }
    public Product? Product { get; set; }
}

/// <summary>RL-53 DecisionRequestCandidateAsset — a candidate asset in the request order.</summary>
public class DecisionRequestCandidateAsset
{
    public Guid DecisionRequestId { get; set; }
    public int CandidateSequence { get; set; }
    public Guid ProductAssetId { get; set; }

    public DecisionRequest? DecisionRequest { get; set; }
    public ProductAsset? ProductAsset { get; set; }
}

/// <summary>RL-38 DecisionResult — the deterministic result bound to a request and rule version.</summary>
public class DecisionResult
{
    public Guid DecisionResultId { get; set; } = Guid.CreateVersion7();
    public Guid DecisionRequestId { get; set; }
    public Guid RuleVersionId { get; set; }
    public string? RecommendedCandidateCode { get; set; }
    public string? Summary { get; set; }
    public DateTimeOffset ComputedAt { get; set; }

    public DecisionRequest? DecisionRequest { get; set; }
    public RuleVersion? RuleVersion { get; set; }
    public ICollection<DecisionResultItem> Items { get; set; } = [];
    public ICollection<DecisionExplanation> Explanations { get; set; } = [];
}

/// <summary>
/// RL-54 DecisionResultItem — one ranked candidate with its per-criterion contributions, so the
/// score is traceable to its inputs rather than an opaque number.
/// </summary>
public class DecisionResultItem
{
    public Guid DecisionResultId { get; set; }
    public int CandidateSequence { get; set; }
    public Guid ProductId { get; set; }
    public int Rank { get; set; }
    public decimal Score { get; set; }

    /// <summary>JSON array of {criterionCode, rawValue, normalizedScore, weight, contribution}.</summary>
    public string ScoreBreakdownJson { get; set; } = "[]";

    public DecisionResult? DecisionResult { get; set; }
    public Product? Product { get; set; }
}

/// <summary>
/// RL-39 DecisionExplanation — explanatory text attached to a result. AI-generated explanations
/// are labelled and never authoritative (BR-15, LP-10).
/// </summary>
public class DecisionExplanation
{
    public Guid DecisionExplanationId { get; set; } = Guid.CreateVersion7();
    public Guid DecisionResultId { get; set; }
    public string ProducerTypeCode { get; set; } = ProducerTypeCodes.AiGenerated;
    public string Content { get; set; } = string.Empty;
    public bool IsAuthoritative { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public DecisionResult? DecisionResult { get; set; }
}

/// <summary>RL-41 SavedComparison — a user-saved comparison of products.</summary>
public class SavedComparison
{
    public Guid SavedComparisonId { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public User? User { get; set; }
    public ICollection<SavedComparisonItem> Items { get; set; } = [];
}

/// <summary>RL-51 SavedComparisonItem — a product in a saved comparison, in display order.</summary>
public class SavedComparisonItem
{
    public Guid SavedComparisonId { get; set; }
    public int DisplaySequence { get; set; }
    public Guid ProductId { get; set; }

    public SavedComparison? SavedComparison { get; set; }
    public Product? Product { get; set; }
}

/// <summary>
/// RL-42 AuditRecord — append-only audit of sensitive and lifecycle events.
/// <para>
/// The target is a type + identifier pair. The event catalogue is deferred (UD-06), so this store
/// accepts whatever the application records and defines no policy of its own. Records never contain
/// secrets or unnecessary personal data.
/// </para>
/// </summary>
public class AuditRecord
{
    public Guid AuditRecordId { get; set; } = Guid.CreateVersion7();
    public string Action { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public string? TargetId { get; set; }
    public string Outcome { get; set; } = string.Empty;
    public Guid? ActorUserId { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset EventAt { get; set; }
    public string? MetadataJson { get; set; }
}
