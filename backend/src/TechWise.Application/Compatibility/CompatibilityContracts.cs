namespace TechWise.Application.Compatibility;

public static class CompatibilityOutcomes
{
    public const string Compatible = "Compatible";
    public const string Incompatible = "Incompatible";
    public const string Conditional = "Conditional";

    /// <summary>
    /// The category does not declare compatibility support, so the question does not apply. This is
    /// distinct from <see cref="Unknown"/>: Unknown means "the category supports this question but no
    /// assertion is recorded", NotApplicable means "this category does not support the question".
    /// </summary>
    public const string NotApplicable = "NotApplicable";

    /// <summary>Never stored: the absence of an assertion means Unknown (OD-08, BR-13).</summary>
    public const string Unknown = "Unknown";
}

/// <summary>
/// A directional compatibility verdict. <see cref="IsUnknown"/> is true when no assertion exists;
/// the reverse direction is never inferred from the forward one. <see cref="IsNotApplicable"/> is
/// true when one of the products belongs to a category that does not support compatibility.
/// </summary>
public sealed record CompatibilityVerdict(
    Guid SubjectProductId,
    string SubjectProductName,
    Guid TargetProductId,
    string TargetProductName,
    string RelationshipType,
    string Outcome,
    bool IsUnknown,
    IReadOnlyList<string> Conditions,
    string Explanation,
    string? SourceReference,
    DateTimeOffset? RecordedAt,
    bool IsNotApplicable = false);

public interface ICompatibilityService
{
    /// <summary>Returns <c>null</c> only when a product does not exist.</summary>
    Task<CompatibilityVerdict?> EvaluateAsync(
        Guid subjectProductId,
        Guid targetProductId,
        string? relationshipType,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CompatibilityVerdict>> GetAssertionsAsync(
        Guid productId,
        CancellationToken cancellationToken = default);
}
