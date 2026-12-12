using Microsoft.Extensions.Logging;
using TechWise.Application.Catalog;
using TechWise.Application.Search;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Search;

/// <summary>
/// AI-assisted search executed alongside the deterministic parser.
/// <para>
/// The provider interprets the sentence against the schema for every category. The backend validates
/// the proposal strictly (a single unknown field or undeclared value rejects the whole plan), maps
/// it onto the same typed requirements as Phase 4, applies every hard filter in SQL over recorded
/// facts, and ranks with deterministic relevance rules. A failed attempt reports why so the UI can
/// label the deterministic fallback honestly.
/// </para>
/// </summary>
public sealed class AiCatalogueSearchService(
    TechWiseDbContext context,
    ICatalogService catalog,
    IAiSearchInterpreter interpreter,
    ILogger<AiCatalogueSearchService> logger)
{
    public async Task<AiSearchAttempt> TrySearchAsync(
        SearchRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!interpreter.IsConfigured)
        {
            return AiSearchAttempt.Fallback(AiSearchAttempt.Reasons.NotConfigured);
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return AiSearchAttempt.Fallback(AiSearchAttempt.Reasons.EmptyQuery);
        }

        try
        {
            var schema = await CatalogueSchemaBuilder
                .BuildAsync(context, cancellationToken)
                .ConfigureAwait(false);

            if (schema.Categories.Count == 0)
            {
                return AiSearchAttempt.Fallback(AiSearchAttempt.Reasons.EmptySchema);
            }

            AiSearchIntent? intent = null;
            ValidatedAiSearch? validated = null;

            // A free/quantized model occasionally answers with prose or an empty plan. One retry is
            // cheap compared with showing the shopper an uninterpreted result set, and each attempt
            // is still validated whole before any filter runs.
            const int maxAttempts = 2;

            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                intent = await interpreter
                    .InterpretAsync(request.Text, schema, cancellationToken)
                    .ConfigureAwait(false);

                if (intent is null)
                {
                    continue;
                }

                validated = AiSearchIntentValidator.ValidateStrict(intent, schema);

                if (IsUsable(validated))
                {
                    break;
                }

                if (attempt < maxAttempts)
                {
                    logger.LogDebug(
                        "AI search attempt {Attempt} produced no usable plan; retrying once.",
                        attempt);
                }
            }

            if (validated is not { } plan || !IsUsable(plan))
            {
                var reason = intent is null
                    ? AiSearchAttempt.Reasons.MalformedResponse
                    : validated is null
                        ? AiSearchAttempt.Reasons.ValidatorRejected
                        : AiSearchAttempt.Reasons.NoStructuralSignal;

                logger.LogInformation(
                    "AI search was not applied ({Reason}; category={Category}, brand={Brand}); deterministic search will run.",
                    reason,
                    intent?.Category ?? "(none)",
                    intent?.Brand ?? "(none)");

                return AiSearchAttempt.Fallback(reason);
            }

            var requirements = AiRequirementBuilder.Build(plan, schema);
            var terms = BuildTerms(plan, schema);

            var (results, relaxed) = await QueryWithRelaxationAsync(
                    requirements,
                    request,
                    cancellationToken)
                .ConfigureAwait(false);

            var explanation = relaxed
                ? "No product records matched every requirement exactly. The closest products in the requested category are shown, ranked by the interpreted request; the AI proposal itself was validated against the live catalogue before any filter ran."
                : string.IsNullOrWhiteSpace(plan.Summary)
                    ? "The AI interpreted the request. Every field was validated against the live catalogue before the SQL filter ran."
                    : $"{plan.Summary} The AI plan was validated against the live catalogue; filtering and ranking were executed in SQL over recorded facts.";

            if (relaxed)
            {
                terms.Add(new InterpretedTerm(
                    "nearest matches",
                    "no record matched every requirement; exact filters were relaxed for this result set"));
            }

            var interpretation = new RequirementInterpretation(
                request.Text,
                requirements,
                terms,
                MatchesNothing: results.Total == 0,
                AiInterpretationWouldHelp: false,
                Explanation: explanation);

            logger.LogInformation(
                "AI search applied model {Model} with {HardFilters} hard filter(s), {TypedFilters} typed attribute filter(s) and {SoftPreferences} preference(s).",
                interpreter.ModelName,
                plan.HardFilters.Count,
                requirements.AttributeConstraints.Count,
                plan.SoftPreferences.Count);

            return AiSearchAttempt.Applied(
                new SearchResponse(interpretation, results, AiSearchExecutors.AiGrounded));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            logger.LogWarning("AI search timed out; deterministic search will run.");
            return AiSearchAttempt.Fallback(AiSearchAttempt.Reasons.Timeout);
        }
        catch (Exception exception)
        {
            // A provider or parsing failure must never break search. The deterministic path remains.
            logger.LogWarning(
                "AI search failed with {ExceptionType}; deterministic search will run.",
                exception.GetType().Name);
            return AiSearchAttempt.Fallback(AiSearchAttempt.Reasons.ProviderError);
        }
    }

    /// <summary>
    /// A plan is usable only when it carries an interpreted signal that can change the result set.
    /// Keywords alone only add a small ranking bonus in SQL and would return every product, so such
    /// a plan is retried once and then left to the deterministic parser.
    /// </summary>
    private static bool IsUsable(ValidatedAiSearch? validated) =>
        validated?.HasStructuralSignal is true;

    /// <summary>
    /// Runs the strict plan first. A strict plan that matches nothing is usually caused by one
    /// over-specific imported fact value, so the text facts are dropped and the query is retried;
    /// if that is also empty, all fact filters are dropped. The result set is always marked as
    /// relaxed so the shopper is told that no record matched every requirement.
    /// </summary>
    private async Task<(PagedResult<RankedProduct> Results, bool Relaxed)> QueryWithRelaxationAsync(
        StructuredRequirements requirements,
        SearchRequest request,
        CancellationToken cancellationToken)
    {
        var attempts = new List<StructuredRequirements> { requirements };

        if (requirements.FactConstraints.Any(constraint => constraint.TextValue is not null))
        {
            attempts.Add(requirements with
            {
                FactConstraints = requirements.FactConstraints
                    .Where(constraint => constraint.TextValue is null)
                    .ToList()
            });
        }

        if (requirements.FactConstraints.Count > 0
            && attempts[^1].FactConstraints.Count > 0)
        {
            attempts.Add(requirements with { FactConstraints = [] });
        }

        PagedResult<RankedProduct>? last = null;

        for (var index = 0; index < attempts.Count; index++)
        {
            last = await catalog.QueryAsync(
                    new ProductQuery(attempts[index], request.Sort, request.Page, request.PageSize),
                    cancellationToken)
                .ConfigureAwait(false);

            if (last.Total > 0)
            {
                return (last, index > 0);
            }
        }

        return (last!, false);
    }

    private static List<InterpretedTerm> BuildTerms(ValidatedAiSearch validated, CatalogueSchema schema)
    {
        var terms = new List<InterpretedTerm>();

        if (validated.CategoryCode is { } category)
        {
            var name = schema.Categories.FirstOrDefault(item => item.Code == category)?.Name ?? category;
            terms.Add(new InterpretedTerm(name, $"category: {name}"));
        }

        if (validated.Brand is { } brand)
        {
            terms.Add(new InterpretedTerm(brand, $"brand filter: {brand}"));
        }

        if (validated.MinPrice is { } minPrice && validated.MaxPrice is { } maxPrice)
        {
            terms.Add(new InterpretedTerm(
                $"price {minPrice:0.##}-{maxPrice:0.##}",
                $"price between {minPrice:0.##} and {maxPrice:0.##}"));
        }
        else if (validated.MaxPrice is { } ceiling)
        {
            terms.Add(new InterpretedTerm($"under {ceiling:0.##}", $"price at most {ceiling:0.##}"));
        }
        else if (validated.MinPrice is { } floor)
        {
            terms.Add(new InterpretedTerm($"over {floor:0.##}", $"price at least {floor:0.##}"));
        }

        foreach (var criterion in validated.HardFilters)
        {
            var value = criterion.TextValue ?? criterion.Value?.ToString("0.####") ?? string.Empty;
            terms.Add(new InterpretedTerm(
                $"{criterion.Field}: {value}",
                $"required {criterion.Field} {Humanise(criterion.Operator)} {value}".Trim()));
        }

        foreach (var criterion in validated.SoftPreferences)
        {
            var value = criterion.TextValue ?? criterion.Value?.ToString("0.####") ?? string.Empty;
            terms.Add(new InterpretedTerm(
                $"{criterion.Field}: {value}",
                $"preferred {criterion.Field} {Humanise(criterion.Operator)} {value} (ranking only)".Trim()));
        }

        if (validated.Keywords.Count > 0)
        {
            terms.Add(new InterpretedTerm(
                "keywords",
                string.Join(", ", validated.Keywords)));
        }

        return terms;
    }

    private static string Humanise(string op) => op switch
    {
        "contains" => "contains",
        "equals" => "equals",
        "not_contains" => "excludes",
        "gte" => "at least",
        "lte" => "at most",
        "between" => "between",
        _ => op
    };
}
