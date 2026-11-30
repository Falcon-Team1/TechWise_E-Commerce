namespace TechWise.Domain.Entities;

/// <summary>
/// RL-26 CompatibilityRule — versioned rule that can qualify an assertion.
/// </summary>
public class CompatibilityRule
{
    public Guid CompatibilityRuleId { get; set; } = Guid.CreateVersion7();
    public string RuleCode { get; set; } = string.Empty;
    public string VersionLabel { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<CompatibilityRelationship> Relationships { get; set; } = [];
    public ICollection<CompatibilityCondition> Conditions { get; set; } = [];
}

/// <summary>
/// RL-25 CompatibilityRelationship — one directional assertion.
/// <para>
/// Only Compatible, Incompatible, and Conditional are stored. The absence of a row means Unknown
/// (OD-08, BR-13, LP-09); direction is explicit and is never reversed automatically.
/// </para>
/// </summary>
public class CompatibilityRelationship
{
    public Guid CompatibilityRelationshipId { get; set; } = Guid.CreateVersion7();
    public Guid SubjectProductId { get; set; }
    public Guid TargetProductId { get; set; }

    /// <summary>Assertion direction, for example <c>fits</c> or <c>powers</c>.</summary>
    public string RelationshipTypeCode { get; set; } = "compatible_with";

    public string OutcomeCode { get; set; } = CompatibilityOutcomeCodes.Compatible;
    public Guid? SourceId { get; set; }
    public Guid? RuleId { get; set; }
    public string? Rationale { get; set; }
    public DateTimeOffset RecordedAt { get; set; }

    public Product? SubjectProduct { get; set; }
    public Product? TargetProduct { get; set; }
    public ProductSource? Source { get; set; }
    public CompatibilityRule? Rule { get; set; }
    public ICollection<CompatibilityCondition> Conditions { get; set; } = [];
}

/// <summary>RL-27 CompatibilityCondition — condition that must hold for a Conditional assertion.</summary>
public class CompatibilityCondition
{
    public Guid CompatibilityConditionId { get; set; } = Guid.CreateVersion7();
    public Guid CompatibilityRelationshipId { get; set; }
    public string ConditionCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public CompatibilityRelationship? CompatibilityRelationship { get; set; }
}
