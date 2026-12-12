using TechWise.Application.Decision;

namespace TechWise.Application.Account;

/// <summary>
/// One persisted "Help me choose" session in list form. Every value comes from a stored decision
/// request and its stored result; nothing is recomputed on read.
/// </summary>
public sealed record DecisionHistorySummary(
    Guid DecisionRequestId,
    DateTimeOffset CreatedAt,
    string? IntentText,
    decimal? BudgetMaximum,
    string CurrencyCode,
    int CandidateCount,
    string? RecommendedProductName,
    decimal? TopScore);

/// <summary>A candidate considered by the decision run, with any owned units recorded for it.</summary>
public sealed record DecisionHistoryCandidate(
    Guid ProductId,
    string Name,
    string Brand,
    string CategoryCode,
    IReadOnlyList<Guid> ProductAssetIds);

/// <summary>One ranked result row, retaining the stored score breakdown for traceability.</summary>
public sealed record DecisionHistoryRank(
    Guid ProductId,
    string Name,
    int Rank,
    decimal Score,
    IReadOnlyList<CriterionContribution> Breakdown);

public sealed record DecisionHistoryDetail(
    Guid DecisionRequestId,
    DateTimeOffset CreatedAt,
    string? IntentText,
    decimal? BudgetMaximum,
    string CurrencyCode,
    string RuleCode,
    string RuleVersionLabel,
    string? Summary,
    IReadOnlyList<DecisionHistoryCandidate> Candidates,
    IReadOnlyList<DecisionHistoryRank> Ranking);

/// <summary>
/// Reads the persisted decision sessions written by <see cref="IDecisionService"/>. Ownership is
/// enforced by filtering on the requesting user; another user's session is reported as not found.
/// </summary>
public interface IDecisionHistoryService
{
    Task<IReadOnlyList<DecisionHistorySummary>> ListAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<DecisionHistoryDetail?> GetAsync(
        Guid userId,
        Guid decisionRequestId,
        CancellationToken cancellationToken = default);
}
