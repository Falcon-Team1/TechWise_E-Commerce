using Microsoft.EntityFrameworkCore;
using TechWise.Application.Lifecycle;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Lifecycle;

/// <summary>
/// Deterministic Buy vs Upgrade vs Resell vs Retain comparison.
/// <para>
/// The project specification defines the lifecycle options but fixes no formula, so this rule set is
/// an implementation decision recorded in <c>docs/DATABASE_IMPLEMENTATION.md</c>. Every score is
/// computed from stored ownership, price, and specification data, and every assumption is returned
/// with the advice so the result is auditable.
/// </para>
/// </summary>
public sealed class LifecycleAdvisorService(TechWiseDbContext context, TimeProvider timeProvider) : ILifecycleAdvisorService
{
    public async Task<LifecycleAdvice?> AdviseAsync(
        Guid userId,
        LifecycleAdviceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var asset = await context.ProductAssets
            .AsNoTracking()
            .Include(item => item.Product)
            .Include(item => item.OwnershipPeriods)
            .Include(item => item.Listings)
            .FirstOrDefaultAsync(item => item.ProductAssetId == request.ProductAssetId, cancellationToken)
            .ConfigureAwait(false);

        if (asset is null)
        {
            return null;
        }

        var activePeriod = asset.OwnershipPeriods
            .FirstOrDefault(period => period.StatusCode == OwnershipPeriodStatusCodes.Active && period.PeriodEndAt is null);

        if (activePeriod is null || activePeriod.UserId != userId)
        {
            return null;
        }

        var assetFacts = await context.ProductFacts
            .AsNoTracking()
            .Where(fact => fact.ProductId == asset.ProductId
                           && fact.AttributeDefinition != null
                           && fact.NumericValue != null
                           && !fact.IsSuperseded)
            .Select(fact => new { fact.AttributeDefinition!.AttributeCode, fact.NumericValue })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        decimal? AssetFact(string code) =>
            assetFacts.FirstOrDefault(fact => fact.AttributeCode == code)?.NumericValue;

        Product? candidate = null;
        var candidateFacts = new List<(string AttributeCode, decimal? NumericValue)>();

        if (request.CandidateProductId is { } candidateId)
        {
            candidate = await context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(product => product.ProductId == candidateId, cancellationToken)
                .ConfigureAwait(false);

            var candidateRows = await context.ProductFacts
                .AsNoTracking()
                .Where(fact => fact.ProductId == candidateId
                               && fact.AttributeDefinition != null
                               && fact.NumericValue != null
                               && !fact.IsSuperseded)
                .Select(fact => new { fact.AttributeDefinition!.AttributeCode, fact.NumericValue })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            candidateFacts = candidateRows
                .Select(row => (row.AttributeCode, row.NumericValue))
                .ToList();
        }

        decimal? CandidateFact(string code) =>
            candidateFacts.FirstOrDefault(fact => fact.AttributeCode == code).NumericValue;

        var latestEligibility = await context.ListingEligibilityAssessments
            .AsNoTracking()
            .Where(assessment => assessment.ProductAssetId == asset.ProductAssetId)
            .OrderByDescending(assessment => assessment.AssessedAt)
            .Select(assessment => assessment.OutcomeCode)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var latestListing = asset.Listings
            .OrderByDescending(listing => listing.UpdatedAt)
            .FirstOrDefault();

        var resaleEligible = latestEligibility == EligibilityOutcomeCodes.Eligible
                             || (latestListing is not null && ListingStatusCodes.Live.Contains(latestListing.StatusCode));

        var now = timeProvider.GetUtcNow();
        var ageMonths = Math.Max(0, (now - asset.FirstAcquiredAt).TotalDays / 30.44);

        var referencePrice = asset.Product?.ReferencePrice;
        var resaleValue = latestListing?.AskingPrice
                          ?? (referencePrice is { } cataloguePrice ? Math.Round(cataloguePrice * 0.55m, 2) : (decimal?)null);

        var candidatePrice = candidate?.ReferencePrice;
        var upgradeNetCost = candidatePrice is { } buyPrice && resaleValue is { } tradeIn
            ? Math.Max(0m, buyPrice - tradeIn)
            : candidatePrice;

        var currentPerformance = AssetFact("gpu_tier") ?? (AssetFact("ram_gb") is { } assetMemory ? assetMemory * 100m : null);
        var candidatePerformance = CandidateFact("gpu_tier") ?? (CandidateFact("ram_gb") is { } candidateMemory ? candidateMemory * 100m : null);
        var isUpgrade = currentPerformance is not null
                        && candidatePerformance is not null
                        && candidatePerformance > currentPerformance;

        var options = new List<LifecycleOption>();

        // ---------------------------------------------------------------- retain
        var retainReasons = new List<string>
        {
            "Keeps the current product asset, its ownership history, and its first acquisition date."
        };
        decimal retainScore = 0.40m;

        if (ageMonths < 6)
        {
            retainScore += 0.20m;
            retainReasons.Add("The asset is less than six months old.");
        }

        if (!resaleEligible)
        {
            retainScore += 0.15m;
            retainReasons.Add("The asset is not currently eligible for a second-life listing.");
        }

        options.Add(new LifecycleOption("Retain", "Keep the current device", Math.Round(retainScore, 4), 0m, retainReasons));

        // ---------------------------------------------------------------- resell
        var resellReasons = new List<string> { "Closes the current ownership period and opens a new one for the buyer." };
        decimal resellScore = 0.35m;

        if (resaleEligible)
        {
            resellScore += 0.25m;
            resellReasons.Add("A platform eligibility assessment allows a second-life listing.");
        }
        else
        {
            resellReasons.Add("No Eligible listing assessment exists yet, so resale cannot proceed.");
        }

        if (ageMonths >= 12)
        {
            resellScore += 0.15m;
            resellReasons.Add("The asset is more than a year old, which favours recovering value.");
        }

        options.Add(new LifecycleOption(
            "Resell",
            "List the current device on the second-life marketplace",
            Math.Round(resellScore, 4),
            resaleValue is { } value ? -value : null,
            resellReasons));

        // --------------------------------------------------------------- upgrade
        var upgradeReasons = new List<string>();
        decimal upgradeScore = 0.25m;

        if (candidate is null)
        {
            upgradeReasons.Add("No candidate product was supplied, so an upgrade cannot be evaluated.");
        }
        else if (isUpgrade)
        {
            upgradeScore += 0.30m;
            upgradeReasons.Add($"The candidate has a stronger performance signal than the current asset.");
        }
        else
        {
            upgradeReasons.Add("The candidate does not have a stronger stored performance signal.");
        }

        if (resaleEligible)
        {
            upgradeScore += 0.15m;
            upgradeReasons.Add("The current asset can be resold, which offsets the upgrade cost.");
        }

        if (request.Budget is { } budget && upgradeNetCost is { } netCost && netCost <= budget)
        {
            upgradeScore += 0.15m;
            upgradeReasons.Add($"Estimated net upgrade cost {netCost:0} is within the stated budget {budget:0}.");
        }

        options.Add(new LifecycleOption(
            "Upgrade",
            "Replace the current device with the candidate",
            Math.Round(upgradeScore, 4),
            upgradeNetCost,
            upgradeReasons));

        // ------------------------------------------------------------------- buy
        var buyReasons = new List<string>();
        decimal buyScore = 0.20m;

        if (candidate is not null && request.Budget is { } buyBudget && candidatePrice is { } listedPrice && listedPrice <= buyBudget)
        {
            buyScore += 0.30m;
            buyReasons.Add($"The candidate price {listedPrice:0} is within the stated budget {buyBudget:0}.");
        }

        if (!resaleEligible)
        {
            buyScore += 0.10m;
            buyReasons.Add("Because the current asset cannot be resold, this option keeps it as a spare.");
        }

        options.Add(new LifecycleOption(
            "Buy",
            "Buy the candidate and keep the current device",
            Math.Round(buyScore, 4),
            candidatePrice,
            buyReasons));

        var ordered = options
            .OrderByDescending(option => option.Score)
            .ThenBy(option => TieBreak(option.Code))
            .ToList();

        var recommended = ordered[0];

        var assumptions = new List<string>
        {
            "No payment, escrow, delivery, or physical inspection is implemented in this phase.",
            resaleValue is not null && latestListing is null
                ? "No listing price exists, so resale value is estimated at 55% of the catalogue reference price."
                : "Resale value uses the latest asking price when a listing exists.",
            "Performance comparison uses the stored graphics tier, falling back to installed memory.",
            "An upgrade is only recommended when the candidate has a stronger stored performance signal."
        };

        return new LifecycleAdvice(
            asset.ProductAssetId,
            asset.Product?.Name ?? string.Empty,
            recommended.Code,
            ordered,
            assumptions,
            $"Recommended option: {recommended.Title}. Computed deterministically from stored ownership, price, and specification data; no AI provider participated.");
    }

    private static int TieBreak(string code) => code switch
    {
        "Upgrade" => 0,
        "Resell" => 1,
        "Retain" => 2,
        _ => 3
    };
}
