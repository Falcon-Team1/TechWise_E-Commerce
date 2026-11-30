using TechWise.Application.Catalog;

namespace TechWise.Application.Comparison;

/// <summary>One cell of the comparison matrix. Missing facts stay missing instead of being guessed.</summary>
public sealed record ComparisonValue(string? DisplayValue, string VerificationStatus, bool IsMissing);

/// <summary>One aligned attribute row across all compared products.</summary>
public sealed record ComparisonAttribute(
    string Group,
    string AttributeCode,
    string DisplayName,
    string? Unit,
    IReadOnlyList<ComparisonValue> Values,
    bool HasDifference);

public sealed record ComparisonProduct(
    Guid ProductId,
    string Name,
    string Brand,
    string ModelNumber,
    string CategoryCode,
    string CategoryName,
    decimal? ReferencePrice,
    string? CurrencyCode,
    int ReviewCount,
    double? AverageRating,
    int VerifiedFactCount,
    int UnsourcedFactCount,
    bool ContainsDemoData,
    IReadOnlyList<ProductImageSummary> Images);

/// <summary>
/// Backend-composed comparison. Every value comes from the product truth layer; compatibility comes
/// from stored assertions, and an absent assertion is reported as Unknown rather than Compatible.
/// </summary>
public sealed record ComparisonResult(
    IReadOnlyList<ComparisonProduct> Products,
    IReadOnlyList<ComparisonAttribute> Attributes,
    IReadOnlyList<string> Notices);

public sealed record ComparisonOutcome(
    ComparisonResult? Result,
    string? ErrorCode,
    Guid? MissingProductId,
    string? Message);

public interface IComparisonService
{
    Task<ComparisonOutcome> CompareAsync(
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default);
}
