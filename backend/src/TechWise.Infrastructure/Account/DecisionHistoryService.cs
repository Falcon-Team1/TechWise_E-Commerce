using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechWise.Application.Account;
using TechWise.Application.Decision;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Account;

/// <summary>
/// Reads the decision sessions that <see cref="Decision.DecisionService"/> already persists. A read
/// is always scoped to the requesting user; another user's session is reported exactly like a
/// missing one.
/// </summary>
public sealed class DecisionHistoryService(TechWiseDbContext context) : IDecisionHistoryService
{
    private static readonly JsonSerializerOptions BreakdownJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<IReadOnlyList<DecisionHistorySummary>> ListAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var requests = await QueryOwned(userId)
            .OrderByDescending(request => request.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return requests.Select(ToSummary).ToList();
    }

    public async Task<DecisionHistoryDetail?> GetAsync(
        Guid userId,
        Guid decisionRequestId,
        CancellationToken cancellationToken = default)
    {
        var request = await QueryOwned(userId)
            .FirstOrDefaultAsync(item => item.DecisionRequestId == decisionRequestId, cancellationToken)
            .ConfigureAwait(false);

        return request is null ? null : ToDetail(request);
    }

    private IQueryable<TechWise.Domain.Entities.DecisionRequest> QueryOwned(Guid userId) =>
        context.DecisionRequests
            .AsNoTracking()
            .Where(request => request.RequestedByUserId == userId)
            .Include(request => request.CandidateProducts)
                .ThenInclude(candidate => candidate.Product!)
                    .ThenInclude(product => product.Category)
            .Include(request => request.CandidateAssets)
                .ThenInclude(candidate => candidate.ProductAsset)
            .Include(request => request.Results)
                .ThenInclude(result => result.Items)
                    .ThenInclude(item => item.Product)
            .Include(request => request.Results)
                .ThenInclude(result => result.RuleVersion)
                    .ThenInclude(version => version!.ScoringRule)
            .Include(request => request.RuleVersion)
                .ThenInclude(version => version!.ScoringRule);

    private static DecisionHistorySummary ToSummary(TechWise.Domain.Entities.DecisionRequest request)
    {
        var result = LatestResult(request);
        var top = result?.Items.OrderBy(item => item.Rank).FirstOrDefault();

        return new DecisionHistorySummary(
            request.DecisionRequestId,
            request.CreatedAt,
            request.IntentText,
            request.BudgetMaximum,
            request.CurrencyCode,
            request.CandidateProducts.Count,
            top?.Product?.Name,
            top?.Score);
    }

    private static DecisionHistoryDetail ToDetail(TechWise.Domain.Entities.DecisionRequest request)
    {
        var result = LatestResult(request);
        var assetsByProduct = request.CandidateAssets
            .Where(candidate => candidate.ProductAsset is not null)
            .GroupBy(candidate => candidate.ProductAsset!.ProductId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<Guid>)group
                    .OrderBy(candidate => candidate.CandidateSequence)
                    .Select(candidate => candidate.ProductAssetId)
                    .ToList());

        var candidates = request.CandidateProducts
            .OrderBy(candidate => candidate.CandidateSequence)
            .Select(candidate => new DecisionHistoryCandidate(
                candidate.ProductId,
                candidate.Product?.Name ?? "Unavailable product",
                candidate.Product?.BrandReference ?? string.Empty,
                candidate.Product?.Category?.CategoryCode ?? "unknown",
                assetsByProduct.TryGetValue(candidate.ProductId, out var assetIds) ? assetIds : []))
            .ToList();

        var ranking = result?.Items
            .OrderBy(item => item.Rank)
            .Select(item => new DecisionHistoryRank(
                item.ProductId,
                item.Product?.Name ?? "Unavailable product",
                item.Rank,
                item.Score,
                ParseBreakdown(item.ScoreBreakdownJson)))
            .ToList() ?? [];

        return new DecisionHistoryDetail(
            request.DecisionRequestId,
            request.CreatedAt,
            request.IntentText,
            request.BudgetMaximum,
            request.CurrencyCode,
            result?.RuleVersion?.ScoringRule?.RuleCode ?? "techwise.default",
            result?.RuleVersion?.VersionLabel ?? "fallback",
            result?.Summary,
            candidates,
            ranking);
    }

    private static TechWise.Domain.Entities.DecisionResult? LatestResult(
        TechWise.Domain.Entities.DecisionRequest request) =>
        request.Results
            .OrderByDescending(result => result.ComputedAt)
            .FirstOrDefault();

    private static IReadOnlyList<CriterionContribution> ParseBreakdown(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var stored = JsonSerializer.Deserialize<List<StoredContribution>>(json, BreakdownJsonOptions) ?? [];

            return stored
                .Select(contribution => new CriterionContribution(
                    contribution.CriterionCode ?? "unknown",
                    Humanise(contribution.CriterionCode),
                    contribution.RawValue,
                    contribution.NormalisedScore,
                    contribution.Weight,
                    contribution.Contribution,
                    contribution.Note ?? string.Empty))
                .ToList();
        }
        catch (JsonException)
        {
            // A stored breakdown that cannot be parsed is not invented; the score itself is still
            // shown and the breakdown is left empty.
            return [];
        }
    }

    private static string Humanise(string? code) =>
        string.IsNullOrWhiteSpace(code)
            ? "Unknown criterion"
            : code.Replace('_', ' ');

    private sealed record StoredContribution(
        string? CriterionCode,
        decimal? RawValue,
        decimal? NormalisedScore,
        decimal Weight,
        decimal Contribution,
        string? Note);
}
