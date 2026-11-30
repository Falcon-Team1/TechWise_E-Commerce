namespace TechWise.Application.Compatibility;

public static class CompatibilityOutcomes
{
    public const string Compatible = "Compatible";
    public const string Incompatible = "Incompatible";
    public const string Conditional = "Conditional";

    /// <summary>Never stored: the absence of an assertion means Unknown (OD-08, BR-13).</summary>
    public const string Unknown = "Unknown";
}

/// <summary>
/// A directional compatibility verdict. <see cref="IsUnknown"/> is true when no assertion exists;
/// the reverse direction is never inferred from the forward one.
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
    DateTimeOffset? RecordedAt);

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
