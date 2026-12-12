namespace TechWise.Application.Decision;

/// <summary>One criterion's contribution to a candidate score, so the score is traceable.</summary>
public sealed record CriterionContribution(
    string CriterionCode,
    string DisplayName,
    decimal? RawValue,
    decimal? NormalisedScore,
    decimal Weight,
    decimal Contribution,
    string Note);

public sealed record CandidateScore(
    Guid ProductId,
    string ProductName,
    string Brand,
    decimal? Price,
    int Rank,
    decimal Score,
    IReadOnlyList<CriterionContribution> Breakdown);

public sealed record DecisionEvaluateRequest(
    IReadOnlyList<Guid> CandidateProductIds,
    IReadOnlyDictionary<string, decimal>? Weights = null,
    decimal? BudgetMaximum = null,
    string? IntentText = null,
    IReadOnlyList<Guid>? CandidateAssetIds = null);

public sealed record DecisionOutcome(
    Guid DecisionResultId,
    string RuleCode,
    string RuleVersionLabel,
    string Formula,
    Guid? RecommendedProductId,
    string? RecommendedProductName,
    decimal? RecommendedScore,
    IReadOnlyList<CandidateScore> Candidates,
    IReadOnlyList<string> Notes);

/// <summary>
/// Deterministic purchase decision engine. It explains every score from stored facts; no opaque
/// model score and no AI provider participate in ranking (BR-01, BR-15).
/// </summary>
public interface IDecisionService
{
    Task<DecisionOutcome> EvaluateAsync(
        DecisionEvaluateRequest request,
        Guid userId,
        CancellationToken cancellationToken = default);
}
