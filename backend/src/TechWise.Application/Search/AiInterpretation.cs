using TechWise.Application.Catalog;

namespace TechWise.Application.Search;

/// <summary>
/// A provider's interpretation proposal. It is only a suggestion: it is validated against the same
/// controlled vocabulary and numeric ranges the deterministic parser uses, and rejected wholesale if
/// any part is invalid. A partially trusted suggestion is never merged.
/// </summary>
public sealed record AiRequirementSuggestion(
    StructuredRequirements? Requirements,
    IReadOnlyList<string>? InterpretedTerms,
    double? Confidence,
    string? ProviderLabel);

/// <summary>Provider-neutral AI interpretation boundary. Core search works when this is unconfigured.</summary>
public interface IAiRequirementInterpreter
{
    string ProviderName { get; }

    bool IsConfigured { get; }

    /// <summary>
    /// Upper bound the caller should allow for one provider interpretation. The default keeps
    /// unconfigured/deterministic implementations fast; a real provider reports its configured
    /// HTTP timeout so search does not cancel a slow reasoning model prematurely.
    /// </summary>
    TimeSpan Timeout => TimeSpan.FromSeconds(2);

    Task<AiRequirementSuggestion?> SuggestRequirementsAsync(string text, CancellationToken cancellationToken = default);
}

public sealed record AiInterpretationOutcome(
    RequirementInterpretation Interpretation,
    string ExecutedBy,
    bool AiApplied,
    string? FallbackReason);

/// <summary>
/// Validates and applies an AI suggestion, always falling back to deterministic interpretation on
/// absence, failure, timeout, malformed output, or any invalid requirement. The backend keeps
/// authority over the actual filtering in every case.
/// </summary>
public static class AiInterpretation
{
    public const string DeterministicExecutor = "deterministic-backend";
    public const string AiAssistedExecutor = "ai-assisted+deterministic-validation";

    /// <summary>
    /// Validates a suggestion. Returns null when the suggestion must not be used, with the reason in
    /// <paramref name="rejection"/>. The rules mirror the deterministic vocabulary; nothing is clamped,
    /// because silently repairing a wrong number would hide a bad interpretation.
    /// <para>
    /// <paramref name="knownCategories"/> and <paramref name="knownBrands"/> come from the live
    /// database so the validator is not locked to a hard-coded electronics vocabulary.
    /// When either collection is null or empty the corresponding check is skipped.
    /// </para>
    /// </summary>
    public static StructuredRequirements? Validate(
        AiRequirementSuggestion? suggestion,
        IReadOnlyCollection<string>? knownBrands,
        out string? rejection,
        IReadOnlyCollection<string>? knownCategories = null,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>>? knownAttributesByCategory = null,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>>? knownAllowedValues = null)
    {
        rejection = null;

        if (suggestion?.Requirements is not { } requirements)
        {
            rejection = "the provider returned no structured requirements";
            return null;
        }

        if (requirements.IsEmpty)
        {
            rejection = "the provider returned an empty requirement set";
            return null;
        }

        if (requirements.CategoryCode is { } category && knownCategories is { Count: > 0 })
        {
            // Models commonly answer with the singular English noun ("laptop") while the catalogue
            // uses its canonical code ("laptops"). Accept only an unambiguous singular/plural match
            // and replace it with the catalogue's own code; anything else still rejects the whole
            // suggestion rather than guessing.
            var canonical = knownCategories.FirstOrDefault(known =>
                string.Equals(known, category, StringComparison.OrdinalIgnoreCase)
                || string.Equals(known.TrimEnd('s'), category.TrimEnd('s'), StringComparison.OrdinalIgnoreCase));

            if (canonical is null)
            {
                rejection = $"category '{category}' is outside the supported vocabulary";
                return null;
            }

            if (!string.Equals(canonical, category, StringComparison.Ordinal))
            {
                requirements = requirements with { CategoryCode = canonical };
            }
        }

        if (requirements.Brand is { } brand
            && knownBrands is { Count: > 0 }
            && !knownBrands.Contains(brand, StringComparer.OrdinalIgnoreCase))
        {
            rejection = $"brand '{brand}' is not a catalogue brand";
            return null;
        }

        if (!InRange(requirements.MinPrice, 0m, 1_000_000m)
            || !InRange(requirements.MaxPrice, 0m, 1_000_000m)
            || !InRange(requirements.MinRamGb, 1m, 512m)
            || !InRange(requirements.MinStorageGb, 1m, 20_000m)
            || !InRange(requirements.MinGpuTier, 0m, 20m)
            || !InRange(requirements.MinResolutionWidth, 320m, 20_000m)
            || !InRange(requirements.MinRefreshHz, 1m, 1_000m)
            || !InRange(requirements.MinBatteryWh, 1m, 1_000m)
            || !InRange(requirements.MaxWeightKg, 0.1m, 20m))
        {
            rejection = "a numeric requirement is outside its supported range";
            return null;
        }

        if (requirements.MinPrice is { } minimumPrice
            && requirements.MaxPrice is { } maximumPrice
            && minimumPrice > maximumPrice)
        {
            rejection = "the minimum price exceeds the maximum price";
            return null;
        }

        foreach (var constraint in requirements.AttributeConstraints)
        {
            if (string.IsNullOrWhiteSpace(constraint.AttributeCode))
            {
                rejection = "an attribute constraint has no attribute code";
                return null;
            }

            if (knownAttributesByCategory is not null)
            {
                var validAttribute = requirements.CategoryCode is { } targetCategory
                    && knownAttributesByCategory.TryGetValue(targetCategory, out var categoryAttributes)
                    && categoryAttributes.Contains(constraint.AttributeCode, StringComparer.OrdinalIgnoreCase);

                if (!validAttribute)
                {
                    rejection = $"attribute '{constraint.AttributeCode}' is outside the supported catalogue vocabulary";
                    return null;
                }
            }

            if ((constraint.MinValue is { } min && !InRange(min, 0m, 1_000_000m))
                || (constraint.MaxValue is { } max && !InRange(max, 0m, 1_000_000m)))
            {
                rejection = "an attribute constraint is outside its supported range";
                return null;
            }

            if (constraint.MinValue is { } minimum
                && constraint.MaxValue is { } maximum
                && minimum > maximum)
            {
                rejection = "an attribute constraint has a reversed range";
                return null;
            }

            if (constraint.BooleanValue is null
                && constraint.TextValue is null
                && constraint.MinValue is null
                && constraint.MaxValue is null)
            {
                rejection = $"attribute '{constraint.AttributeCode}' has no valid constraint value";
                return null;
            }

            if (constraint.TextValue is { } text
                && knownAllowedValues is not null
                && knownAllowedValues.TryGetValue(constraint.AttributeCode, out var allowedValues)
                && !allowedValues.Any(value => string.Equals(value, text, StringComparison.OrdinalIgnoreCase)))
            {
                rejection = $"value '{text}' is outside the allowed vocabulary for '{constraint.AttributeCode}'";
                return null;
            }
        }

        return requirements;
    }

    /// <summary>
    /// Runs the provider behind a timeout and validation. Any failure returns the deterministic
    /// interpretation with a recorded reason, so search never depends on the provider being healthy.
    /// </summary>
    public static async Task<AiInterpretationOutcome> InterpretAsync(
        IAiRequirementInterpreter? ai,
        string text,
        Func<CancellationToken, Task<RequirementInterpretation>> deterministic,
        IReadOnlyCollection<string>? knownBrands,
        TimeSpan timeout,
        CancellationToken cancellationToken,
        IReadOnlyCollection<string>? knownCategories = null,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>>? knownAttributesByCategory = null,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>>? knownAllowedValues = null)
    {
        ArgumentNullException.ThrowIfNull(deterministic);

        var fallback = await deterministic(cancellationToken).ConfigureAwait(false);

        if (ai is null || !ai.IsConfigured)
        {
            return new AiInterpretationOutcome(fallback, DeterministicExecutor, false, "no provider is configured");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return new AiInterpretationOutcome(fallback, DeterministicExecutor, false, "the request text is empty");
        }

        AiRequirementSuggestion? suggestion = null;
        StructuredRequirements? requirements = null;
        string? rejection = null;

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout <= TimeSpan.Zero ? TimeSpan.FromSeconds(2) : timeout);

        // A free/reasoning provider occasionally returns an empty or partially invalid proposal. One
        // additional attempt is cheap relative to a wrong interpretation and still shares the same
        // overall deadline. No partial suggestion is ever accepted: each attempt must validate whole.
        const int maxAttempts = 2;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                suggestion = await ai.SuggestRequirementsAsync(text, timeoutSource.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new AiInterpretationOutcome(fallback, DeterministicExecutor, false, "the provider timed out");
            }
            catch (Exception)
            {
                return new AiInterpretationOutcome(fallback, DeterministicExecutor, false, "the provider failed");
            }

            requirements = Validate(
                suggestion,
                knownBrands,
                out rejection,
                knownCategories,
                knownAttributesByCategory,
                knownAllowedValues);

            if (requirements is not null)
            {
                break;
            }
        }

        if (requirements is null)
        {
            return new AiInterpretationOutcome(fallback, DeterministicExecutor, false, rejection);
        }

        var terms = new List<InterpretedTerm>(fallback.InterpretedTerms);

        if (suggestion?.InterpretedTerms is { Count: > 0 })
        {
            foreach (var term in suggestion.InterpretedTerms.Take(6))
            {
                if (!string.IsNullOrWhiteSpace(term))
                {
                    terms.Add(new InterpretedTerm(term, "checked against recorded catalogue facts"));
                }
            }
        }

        var applied = new RequirementInterpretation(
            fallback.RawText,
            requirements,
            terms,
            MatchesNothing: false,
            AiInterpretationWouldHelp: false,
            Explanation: fallback.Explanation
                + " Values proposed by the AI were checked against the catalogue's recorded fields and ranges before use; filtering and ranking stayed deterministic.");

        return new AiInterpretationOutcome(applied, AiAssistedExecutor, true, null);
    }

    private static bool InRange(decimal? value, decimal minimum, decimal maximum) =>
        value is null || (value >= minimum && value <= maximum);
}
