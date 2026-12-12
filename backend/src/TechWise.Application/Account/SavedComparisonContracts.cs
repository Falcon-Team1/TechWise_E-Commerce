namespace TechWise.Application.Account;

/// <summary>One product inside a saved comparison, with the identity needed to reopen it.</summary>
public sealed record SavedComparisonProduct(
    Guid ProductId,
    string Name,
    string Brand,
    string CategoryCode);

/// <summary>A saved comparison in list form. Items keep their display order.</summary>
public sealed record SavedComparisonSummary(
    Guid SavedComparisonId,
    string Name,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SavedComparisonProduct> Products);

/// <summary>Creates a comparison for the signed-in user. Products must exist and share a category.</summary>
public sealed record SaveComparisonRequest(
    string Name,
    IReadOnlyList<Guid> ProductIds);

public sealed record RenameSavedComparisonRequest(string Name);

/// <summary>
/// Outcome of a saved-comparison operation. <see cref="ErrorCode"/> is one of
/// <c>invalid_request</c>, <c>product_not_found</c>, <c>category_mismatch</c> or <c>not_found</c>.
/// </summary>
public sealed record SavedComparisonResult(
    bool Success,
    SavedComparisonSummary? Comparison,
    string? ErrorCode = null,
    string? Message = null)
{
    public static SavedComparisonResult Ok(SavedComparisonSummary comparison) =>
        new(true, comparison);

    public static SavedComparisonResult Failed(string errorCode, string message) =>
        new(false, null, errorCode, message);
}

/// <summary>Server-side saved comparisons. Anonymous compare stays client-only.</summary>
public interface ISavedComparisonService
{
    Task<SavedComparisonResult> SaveAsync(
        Guid userId,
        SaveComparisonRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SavedComparisonSummary>> ListAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<SavedComparisonResult> GetAsync(
        Guid userId,
        Guid savedComparisonId,
        CancellationToken cancellationToken = default);

    Task<SavedComparisonResult> RenameAsync(
        Guid userId,
        Guid savedComparisonId,
        RenameSavedComparisonRequest request,
        CancellationToken cancellationToken = default);

    Task<SavedComparisonResult> DeleteAsync(
        Guid userId,
        Guid savedComparisonId,
        CancellationToken cancellationToken = default);
}
