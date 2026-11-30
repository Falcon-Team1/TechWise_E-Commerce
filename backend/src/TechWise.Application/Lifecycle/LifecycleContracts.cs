namespace TechWise.Application.Lifecycle;

public sealed record LifecycleAdviceRequest(
    Guid ProductAssetId,
    Guid? CandidateProductId = null,
    decimal? Budget = null);

public sealed record LifecycleOption(
    string Code,
    string Title,
    decimal Score,
    decimal? EstimatedCost,
    IReadOnlyList<string> Reasons);

public sealed record LifecycleAdvice(
    Guid ProductAssetId,
    string ProductName,
    string RecommendedOption,
    IReadOnlyList<LifecycleOption> Options,
    IReadOnlyList<string> Assumptions,
    string Explanation);

/// <summary>
/// Buy vs Upgrade vs Resell vs Retain. The comparison is deterministic and uses stored ownership,
/// price, compatibility, and lifecycle data. No formula for this comparison is fixed by the project
/// specification, so the transparent rule set implemented here is recorded in
/// <c>docs/DATABASE_IMPLEMENTATION.md</c>.
/// </summary>
public interface ILifecycleAdvisorService
{
    Task<LifecycleAdvice?> AdviseAsync(
        Guid userId,
        LifecycleAdviceRequest request,
        CancellationToken cancellationToken = default);
}
