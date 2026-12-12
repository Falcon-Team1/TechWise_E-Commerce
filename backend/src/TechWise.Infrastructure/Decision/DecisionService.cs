using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechWise.Application.Decision;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Decision;

/// <summary>
/// Deterministic, explainable weighted-sum scoring.
/// <para>
/// Raw criterion values come from stored product facts and the reference price. Values are
/// min-max normalised across the candidate set into [0,1]; <c>lower_is_better</c> criteria are
/// inverted. The final score is the weight-normalised sum over criteria with known data, so a
/// missing value lowers confidence but is never treated as a satisfied constraint (BR-12).
/// </para>
/// <para>
/// The criterion-to-fact mapping and the default weights are an implementation decision recorded in
/// <c>docs/DATABASE_IMPLEMENTATION.md</c>: the project specification leaves the exact formula open
/// (UD-10) and requires only that the result be deterministic, versioned, and explainable.
/// </para>
/// </summary>
public sealed class DecisionService(TechWiseDbContext context, TimeProvider timeProvider) : IDecisionService
{
    private const string RuleCode = "techwise.default";

    private static readonly Dictionary<string, decimal> FallbackWeights = new(StringComparer.Ordinal)
    {
        ["performance"] = 0.30m,
        ["price"] = 0.25m,
        ["battery"] = 0.15m,
        ["portability"] = 0.10m,
        ["display"] = 0.10m,
        ["value"] = 0.10m
    };

    public async Task<DecisionOutcome> EvaluateAsync(
        DecisionEvaluateRequest request,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var candidateIds = request.CandidateProductIds?.Distinct().ToList() ?? [];

        // Owned units are an optional, separate candidate dimension. An asset is accepted only when
        // the requesting user holds the open ownership period; another user's asset is rejected
        // exactly like a missing one.
        var requestedAssetIds = request.CandidateAssetIds?.Distinct().ToList() ?? [];
        var ownedAssets = new List<(Guid ProductAssetId, Guid ProductId)>();

        if (requestedAssetIds.Count > 0)
        {
            ownedAssets = (await context.ProductAssets
                    .AsNoTracking()
                    .Where(asset => requestedAssetIds.Contains(asset.ProductAssetId)
                        && asset.OwnershipPeriods.Any(period =>
                            period.UserId == userId
                            && period.PeriodEndAt == null
                            && period.StatusCode == OwnershipPeriodStatusCodes.Active))
                    .Select(asset => new { asset.ProductAssetId, asset.ProductId })
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false))
                .Select(asset => (asset.ProductAssetId, asset.ProductId))
                .ToList();

            if (ownedAssets.Count != requestedAssetIds.Count)
            {
                throw new ArgumentException(
                    "One or more candidate assets do not exist or are not owned by the requesting user.",
                    nameof(request));
            }

            foreach (var asset in ownedAssets)
            {
                if (!candidateIds.Contains(asset.ProductId))
                {
                    candidateIds.Add(asset.ProductId);
                }
            }
        }

        if (candidateIds.Count < 2)
        {
            throw new ArgumentException("At least two candidate products are required.", nameof(request));
        }

        var ruleVersion = await context.RuleVersions
            .AsNoTracking()
            .Include(version => version.ScoringRule)
            .Include(version => version.Weights).ThenInclude(weight => weight.DecisionCriterion)
            .Where(version => version.IsActive && version.ScoringRule!.RuleCode == RuleCode)
            .OrderByDescending(version => version.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var criteria = ruleVersion?.Weights
            .Where(weight => weight.DecisionCriterion is not null)
            .Select(weight => new CriterionDefinition(
                weight.DecisionCriterion!.CriterionCode,
                weight.DecisionCriterion.DisplayName,
                weight.DecisionCriterion.DirectionCode,
                request.Weights is not null && request.Weights.TryGetValue(weight.DecisionCriterion.CriterionCode, out var overrideWeight)
                    ? overrideWeight
                    : weight.Weight))
            .ToList()
            ?? FallbackWeights.Select(pair => new CriterionDefinition(pair.Key, pair.Key, "higher_is_better", pair.Value)).ToList();

        if (criteria.Count == 0)
        {
            criteria = FallbackWeights
                .Select(pair => new CriterionDefinition(pair.Key, pair.Key, "higher_is_better", pair.Value))
                .ToList();
        }

        var products = await context.Products
            .AsNoTracking()
            .Where(product => candidateIds.Contains(product.ProductId))
            .Select(product => new
            {
                product.ProductId,
                product.Name,
                product.BrandReference,
                product.ReferencePrice,
                Facts = product.Facts
                    .Where(fact => fact.AttributeDefinition != null && fact.NumericValue != null && !fact.IsSuperseded)
                    .Select(fact => new { fact.AttributeDefinition!.AttributeCode, fact.NumericValue })
                    .ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (products.Count < 2)
        {
            throw new ArgumentException("At least two existing candidate products are required.", nameof(request));
        }

        var rows = products
            .Select(product =>
            {
                var facts = product.Facts
                    .GroupBy(fact => fact.AttributeCode, StringComparer.Ordinal)
                    .ToDictionary(group => group.Key, group => group.First().NumericValue!.Value, StringComparer.Ordinal);

                var raw = criteria.ToDictionary(
                    criterion => criterion.Code,
                    criterion => RawValue(criterion.Code, facts, product.ReferencePrice, out var note) is { } value
                        ? new RawCriterion(value, note)
                        : new RawCriterion(null, note),
                    StringComparer.Ordinal);

                return new CandidateRow(product.ProductId, product.Name, product.BrandReference, product.ReferencePrice, raw);
            })
            .ToList();

        // Min-max normalisation per criterion across candidates with known values.
        var ranges = criteria.ToDictionary(
            criterion => criterion.Code,
            criterion =>
            {
                var values = rows
                    .Select(row => row.Raw[criterion.Code].Value)
                    .Where(value => value is not null)
                    .Select(value => value!.Value)
                    .ToList();

                return values.Count == 0 ? (Min: 0m, Max: 0m) : (Min: values.Min(), Max: values.Max());
            },
            StringComparer.Ordinal);

        var scored = rows.Select(row =>
        {
            var contributions = new List<CriterionContribution>();
            decimal weightedSum = 0m;
            decimal weightSum = 0m;

            foreach (var criterion in criteria)
            {
                var raw = row.Raw[criterion.Code];

                if (raw.Value is null)
                {
                    contributions.Add(new CriterionContribution(
                        criterion.Code,
                        criterion.DisplayName,
                        null,
                        null,
                        criterion.Weight,
                        0m,
                        raw.Note));
                    continue;
                }

                var (min, max) = ranges[criterion.Code];
                var normalised = max == min
                    ? 0.5m
                    : (raw.Value.Value - min) / (max - min);

                if (string.Equals(criterion.Direction, "lower_is_better", StringComparison.Ordinal))
                {
                    normalised = 1m - normalised;
                }

                var contribution = normalised * criterion.Weight;
                weightedSum += contribution;
                weightSum += criterion.Weight;

                contributions.Add(new CriterionContribution(
                    criterion.Code,
                    criterion.DisplayName,
                    Math.Round(raw.Value.Value, 4),
                    Math.Round(normalised, 4),
                    criterion.Weight,
                    Math.Round(contribution, 4),
                    raw.Note));
            }

            var score = weightSum == 0m ? 0m : Math.Round(weightedSum / weightSum, 4);

            return new { Row = row, Score = score, Contributions = contributions };
        })
        .OrderByDescending(item => item.Score)
        .ThenBy(item => item.Row.Price ?? decimal.MaxValue)
        .ThenBy(item => item.Row.Name, StringComparer.Ordinal)
        .ToList();

        var now = timeProvider.GetUtcNow();
        var best = scored[0];
        var notes = new List<string>
        {
            ruleVersion is null
                ? "The scored rule version was not found in the database, so the documented default weights were used and the result was not persisted."
                : $"Scored with rule '{ruleVersion.ScoringRule?.RuleCode}' version '{ruleVersion.VersionLabel}'.",
            "Missing criterion data is reported as Unknown and excluded from the weighted sum; it is never counted as satisfied."
        };

        var resultId = Guid.Empty;

        if (ruleVersion is not null)
        {
            var decisionRequest = new DecisionRequest
            {
                RequestedByUserId = userId,
                IntentText = request.IntentText,
                RuleVersionId = ruleVersion.RuleVersionId,
                BudgetMaximum = request.BudgetMaximum,
                CreatedAt = now
            };

            var sequence = 1;

            foreach (var candidateId in candidateIds.Where(id => products.Any(product => product.ProductId == id)))
            {
                decisionRequest.CandidateProducts.Add(new DecisionRequestCandidateProduct
                {
                    CandidateSequence = sequence++,
                    ProductId = candidateId
                });
            }

            var assetSequence = 1;

            foreach (var asset in ownedAssets)
            {
                decisionRequest.CandidateAssets.Add(new DecisionRequestCandidateAsset
                {
                    CandidateSequence = assetSequence++,
                    ProductAssetId = asset.ProductAssetId
                });
            }

            var result = new DecisionResult
            {
                DecisionRequestId = decisionRequest.DecisionRequestId,
                RuleVersionId = ruleVersion.RuleVersionId,
                ComputedAt = now,
                RecommendedCandidateCode = best.Row.ProductId.ToString(),
                Summary = $"{best.Row.Name} ranks first with a deterministic score of {best.Score:0.0000} across {scored.Count} candidates."
            };

            var rank = 1;

            foreach (var item in scored)
            {
                result.Items.Add(new DecisionResultItem
                {
                    CandidateSequence = rank,
                    ProductId = item.Row.ProductId,
                    Rank = rank,
                    Score = item.Score,
                    ScoreBreakdownJson = JsonSerializer.Serialize(
                        item.Contributions.Select(contribution => new
                        {
                            criterionCode = contribution.CriterionCode,
                            rawValue = contribution.RawValue,
                            normalisedScore = contribution.NormalisedScore,
                            weight = contribution.Weight,
                            contribution = contribution.Contribution,
                            note = contribution.Note
                        }))
                });

                rank++;
            }

            result.Explanations.Add(new DecisionExplanation
            {
                ProducerTypeCode = ProducerTypeCodes.Deterministic,
                Content = BuildExplanation(best.Row.Name, best.Score, best.Contributions, criteria),
                IsAuthoritative = false,
                CreatedAt = now
            });

            decisionRequest.Results.Add(result);
            context.DecisionRequests.Add(decisionRequest);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            resultId = result.DecisionResultId;
        }

        if (request.BudgetMaximum is { } budget)
        {
            notes.Add($"Budget ceiling {budget:0} applied as context only; the engine ranks all supplied candidates.");
        }

        return new DecisionOutcome(
            resultId,
            ruleVersion?.ScoringRule?.RuleCode ?? RuleCode,
            ruleVersion?.VersionLabel ?? "fallback",
            ruleVersion?.FormulaDescription
                ?? "score = Σ(normalisedValue × weight) / Σ weight over criteria with known values.",
            best.Row.ProductId,
            best.Row.Name,
            best.Score,
            scored.Select((item, index) => new CandidateScore(
                item.Row.ProductId,
                item.Row.Name,
                item.Row.Brand,
                item.Row.Price,
                index + 1,
                item.Score,
                item.Contributions)).ToList(),
            notes);
    }

    private static string BuildExplanation(
        string productName,
        decimal score,
        IReadOnlyList<CriterionContribution> contributions,
        IReadOnlyList<CriterionDefinition> criteria)
    {
        var strongest = contributions
            .Where(contribution => contribution.NormalisedScore is not null)
            .OrderByDescending(contribution => contribution.Contribution)
            .Take(2)
            .Select(contribution => contribution.DisplayName.ToLowerInvariant())
            .ToList();

        var unknown = contributions
            .Where(contribution => contribution.NormalisedScore is null)
            .Select(contribution => contribution.DisplayName.ToLowerInvariant())
            .ToList();

        var explanation = $"{productName} scores {score:0.0000} on a {criteria.Count}-criterion deterministic rule";

        if (strongest.Count > 0)
        {
            explanation += $", strongest on {string.Join(" and ", strongest)}";
        }

        if (unknown.Count > 0)
        {
            explanation += $". Unknown data: {string.Join(", ", unknown)}";
        }

        return explanation + ". This explanation is generated from the stored breakdown and is not authoritative.";
    }

    private static decimal? RawValue(
        string criterionCode,
        IReadOnlyDictionary<string, decimal> facts,
        decimal? price,
        out string note)
    {
        decimal? Value(params string[] keys)
        {
            foreach (var key in keys)
            {
                if (facts.TryGetValue(key, out var value))
                {
                    return value;
                }
            }
            return null;
        }

        switch (criterionCode)
        {
            case "performance":
                // Generic performance: any numeric capability attribute works across categories.
                // Examples: gpu_tier, ram_gb (electronics); cycle_duration_min, capacity_kg (washing machines);
                // storage_gb (tablets); weight_capacity_kg (furniture).
                var perf = Value("gpu_tier", "ram_gb", "cycle_duration_min", "capacity_kg", "storage_gb", "weight_capacity_kg");
                if (perf is { } p)
                {
                    note = $"Performance proxy from recorded attribute: {facts.Keys.First(k => new[] { "gpu_tier", "ram_gb", "cycle_duration_min", "capacity_kg", "storage_gb", "weight_capacity_kg" }.Contains(k, StringComparer.OrdinalIgnoreCase))}.";
                    return p;
                }

                note = "No performance data recorded.";
                return null;

            case "price":
                note = "Reference price from the catalogue.";
                return price;

            case "battery":
                if (Value("battery_wh") is { } wattHours)
                {
                    note = "Battery capacity in Wh.";
                    return wattHours;
                }

                if (Value("battery_mah") is { } milliampHours)
                {
                    note = "Battery capacity in mAh, scaled to a comparable magnitude.";
                    return milliampHours / 100m;
                }

                if (Value("battery_hours") is { } hours)
                {
                    note = "Rated battery life in hours.";
                    return hours;
                }

                note = "No battery data recorded.";
                return null;

            case "portability":
                if (Value("weight_kg") is { } weight)
                {
                    note = "Lower weight is better.";
                    return weight;
                }

                note = "No weight data recorded.";
                return null;

            case "display":
                if (Value("resolution_width") is { } width)
                {
                    note = "Horizontal display resolution.";
                    return width;
                }

                if (Value("screen_size_inches") is { } inches)
                {
                    note = "Screen size in inches.";
                    return inches;
                }

                note = "No display data recorded.";
                return null;

            case "value":
                var performance = Value("gpu_tier", "ram_gb", "cycle_duration_min", "capacity_kg", "storage_gb", "weight_capacity_kg");

                if (performance is null || price is not { } unitPrice || unitPrice <= 0m)
                {
                    note = "Value needs both a performance signal and a price.";
                    return null;
                }

                note = "Performance per unit price.";
                return Math.Round(performance.Value / unitPrice * 10_000m, 4);

            default:
                note = "Unmapped criterion; no data.";
                return null;
        }
    }

    private sealed record CriterionDefinition(string Code, string DisplayName, string Direction, decimal Weight);

    private sealed record RawCriterion(decimal? Value, string Note);

    private sealed record CandidateRow(
        Guid ProductId,
        string Name,
        string Brand,
        decimal? Price,
        IReadOnlyDictionary<string, RawCriterion> Raw);
}
