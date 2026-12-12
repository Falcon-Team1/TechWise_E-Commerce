using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Catalog;
using TechWise.Application.Decision;

namespace TechWise.Infrastructure.Decision;

/// <summary>
/// Deterministic single-product fit assistance. Questions, option values and every check are
/// backend-owned; the AI provider may only write the short narrative summary, and its output is
/// rejected when it invents a number or a currency symbol.
/// <para>
/// The score is explicitly a match with the shopper's stated preferences. It is never presented as
/// AI confidence, and it is suppressed when a must-have fails or too little evidence was recorded.
/// </para>
/// </summary>
public sealed partial class ProductFitService(
    ICatalogService catalog,
    IAiInterpretationService ai,
    ILogger<ProductFitService> logger) : IProductFitService
{
    private const string Deterministic = "deterministic-engine";
    private const string AiExplanation = "ai-assisted+fit-explanation";

    private const string Fit = "fit";
    private const string DoesNotFit = "does_not_fit";
    private const string Unknown = "unknown";
    private const string NotApplicable = "not_applicable";

    private const string NoPreference = "no_pref";

    public async Task<ProductFitPlan> GetPlanAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await LoadAsync(productId, cancellationToken).ConfigureAwait(false);
        var rules = RulesFor(product.CategoryCode);

        return new ProductFitPlan(
            product.ProductId,
            product.Name,
            product.CategoryCode,
            product.ReferencePrice,
            product.CurrencyCode,
            rules.Select(rule => rule.Question).ToList(),
            Deterministic,
            $"Questions use the {product.CategoryName} facts recorded for {product.Name}.");
    }

    public async Task<ProductFitResult> EvaluateAsync(
        Guid productId,
        ProductFitEvaluateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var product = await LoadAsync(productId, cancellationToken).ConfigureAwait(false);
        var rules = RulesFor(product.CategoryCode);
        var answers = NormaliseAnswers(request.Answers, rules);

        if (answers.Count == 0)
        {
            throw new ArgumentException("Answer at least one question to see how the product fits.", nameof(request));
        }

        var checks = new List<ProductFitCheck>();
        var fits = new List<string>();
        var doesNotFit = new List<string>();
        var unknown = new List<string>();

        var answeredWeight = 0m;
        var evaluableWeight = 0m;
        var fitWeight = 0m;
        var mustHaveFailed = false;
        var answered = 0;

        foreach (var rule in rules)
        {
            if (!answers.TryGetValue(rule.Question.Id, out var value) || value == NoPreference)
            {
                continue;
            }

            answered++;
            answeredWeight += rule.Question.Weight;

            var outcome = rule.Evaluate(product, value);
            var answerLabel = OptionLabel(rule.Question, value);
            checks.Add(new ProductFitCheck(
                rule.Question.Id,
                rule.Question.Prompt,
                answerLabel,
                outcome.Status,
                outcome.Explanation,
                outcome.RecordedValue,
                outcome.SourceStatus));

            switch (outcome.Status)
            {
                case Fit:
                    evaluableWeight += rule.Question.Weight;
                    fitWeight += rule.Question.Weight;
                    fits.Add(outcome.Explanation);
                    break;
                case DoesNotFit:
                    evaluableWeight += rule.Question.Weight;
                    mustHaveFailed |= rule.Question.IsMustHave;
                    doesNotFit.Add(outcome.Explanation);
                    break;
                case Unknown:
                    unknown.Add(outcome.Explanation);
                    break;
            }
        }

        var evaluable = checks.Count(check => check.Status is Fit or DoesNotFit);
        var matchPercent = evaluableWeight <= 0m
            ? 0
            : (int)Math.Round(fitWeight / evaluableWeight * 100m, MidpointRounding.AwayFromZero);
        var coverage = answered == 0 ? 0 : (int)Math.Round(evaluable * 100m / answered, MidpointRounding.AwayFromZero);
        var showPercent = !mustHaveFailed && evaluable > 0 && coverage >= 60;

        var matchLabel = mustHaveFailed
            ? "Does not meet a must-have"
            : !showPercent
                ? "Not enough recorded evidence"
                : matchPercent >= 80
                    ? "Strong match with your stated preferences"
                    : matchPercent >= 50
                        ? "Partial match with your stated preferences"
                        : "Weak match with your stated preferences";

        var summary = BuildSummary(product, answered, evaluable, matchLabel, mustHaveFailed);

        logger.LogDebug(
            "Product fit for {ProductId}: {Evaluable}/{Answered} evaluable, mustHaveFailed={MustHaveFailed}.",
            product.ProductId,
            evaluable,
            answered,
            mustHaveFailed);

        return new ProductFitResult(
            product.ProductId,
            product.Name,
            showPercent,
            showPercent ? matchPercent : 0,
            matchLabel,
            answered,
            evaluable,
            coverage,
            checks,
            fits,
            doesNotFit,
            unknown,
            summary,
            Deterministic,
            null);
    }

    /// <summary>
    /// Runs the same deterministic checks again and asks the provider for a short, grounded
    /// narrative. This is a separate call so the shopper sees the result immediately and a slow
    /// provider can never delay or replace the backend's own verdict.
    /// </summary>
    public async Task<ProductFitExplanation> ExplainAsync(
        Guid productId,
        ProductFitEvaluateRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await EvaluateAsync(productId, request, cancellationToken).ConfigureAwait(false);

        if (!ai.IsConfigured)
        {
            return new ProductFitExplanation(
                result.ProductId,
                result.Summary,
                Deterministic,
                "AI provider is not configured.");
        }

        var product = await LoadAsync(productId, cancellationToken).ConfigureAwait(false);
        var explanation = await TryExplainAsync(product, result.Checks, result.Summary, cancellationToken)
            .ConfigureAwait(false);

        return explanation is null
            ? new ProductFitExplanation(
                result.ProductId,
                result.Summary,
                Deterministic,
                "Provider output was unavailable or failed grounding validation; deterministic summary kept.")
            : new ProductFitExplanation(result.ProductId, explanation, AiExplanation, null);
    }

    private async Task<ProductDetail> LoadAsync(Guid productId, CancellationToken cancellationToken)
    {
        var product = await catalog.GetProductAsync(productId, cancellationToken).ConfigureAwait(false);

        if (product is null)
        {
            throw new KeyNotFoundException("Product not found.");
        }

        return product;
    }

    private static Dictionary<string, string> NormaliseAnswers(
        IReadOnlyList<ProductFitAnswer>? supplied,
        IReadOnlyList<FitRule> rules)
    {
        var answers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var answer in supplied ?? [])
        {
            var rule = rules.FirstOrDefault(candidate =>
                string.Equals(candidate.Question.Id, answer.QuestionId, StringComparison.OrdinalIgnoreCase));

            if (rule is null)
            {
                throw new ArgumentException($"Unknown question '{answer.QuestionId}'.", nameof(supplied));
            }

            var value = answer.Value?.Trim() ?? string.Empty;

            if (value.Length == 0)
            {
                continue;
            }

            if (rule.Question.Kind == "number")
            {
                if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var numeric)
                    || numeric < 0m
                    || (rule.Question.Min is { } min && numeric < min)
                    || (rule.Question.Max is { } max && numeric > max))
                {
                    throw new ArgumentException($"'{value}' is not a valid answer for '{rule.Question.Id}'.", nameof(supplied));
                }
            }
            else if (!rule.Question.Options.Any(option => string.Equals(option.Value, value, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException($"'{value}' is not an offered answer for '{rule.Question.Id}'.", nameof(supplied));
            }

            answers[rule.Question.Id] = value;
        }

        return answers;
    }

    private static string OptionLabel(ProductFitQuestion question, string value)
    {
        if (question.Kind == "number")
        {
            return string.IsNullOrWhiteSpace(question.Currency)
                ? value
                : $"{value} {question.Currency}";
        }

        return question.Options.FirstOrDefault(option =>
            string.Equals(option.Value, value, StringComparison.OrdinalIgnoreCase))?.Label ?? value;
    }

    private static string BuildSummary(
        ProductDetail product,
        int answered,
        int evaluable,
        string matchLabel,
        bool mustHaveFailed)
    {
        if (mustHaveFailed)
        {
            return $"{evaluable} of {answered} stated preferences could be checked. At least one must-have is not met by the recorded facts, so no match score is shown.";
        }

        if (evaluable == 0)
        {
            return $"None of the {answered} stated preferences can be checked against the facts recorded for {product.Name}. The catalogue does not say enough to judge fit.";
        }

        return $"{evaluable} of {answered} stated preferences could be checked against the recorded facts for {product.Name}. {matchLabel}.";
    }

    private async Task<string?> TryExplainAsync(
        ProductDetail product,
        IReadOnlyList<ProductFitCheck> checks,
        string deterministicSummary,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new
        {
            product = new
            {
                product.Name,
                product.Brand,
                product.CategoryName,
                price = product.ReferencePrice,
                product.CurrencyCode,
                facts = product.Specifications.Select(spec => new
                {
                    spec.DisplayName,
                    spec.Value,
                    spec.Unit,
                    source = SourceStatus(product, spec.DisplayName)
                })
            },
            checks = checks.Select(check => new
            {
                question = check.Question,
                answer = check.AnswerLabel,
                status = check.Status,
                check.Explanation,
                check.RecordedValue,
                check.SourceStatus
            }),
            deterministicSummary
        });

        var content = await ai.CompleteAsync(
                ExplanationPrompt,
                payload,
                cancellationToken,
                maxTokens: 2500,
                temperature: 0.2)
            .ConfigureAwait(false);

        if (content is null)
        {
            logger.LogDebug("AI fit explanation returned no content; deterministic summary kept.");
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(AiJsonExtractor.Extract(content, "summary"));
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("summary", out var summaryElement)
                || summaryElement.ValueKind != JsonValueKind.String)
            {
                logger.LogDebug("AI fit explanation was not a JSON object with a summary string; {Length} chars returned.", content.Length);
                return null;
            }

            var summary = summaryElement.GetString()?.Trim();

            // The narrative may quote a recorded value, but every number must already exist in the
            // payload. Percentages, scores and currency symbols are never recorded fit evidence.
            var allowedNumbers = NumberPattern().Matches(payload)
                .Select(match => NormaliseNumber(match.Value))
                .ToHashSet(StringComparer.Ordinal);
            var ungrounded = summary is null
                ? null
                : NumberPattern().Matches(summary)
                    .Select(match => NormaliseNumber(match.Value))
                    .FirstOrDefault(number => !allowedNumbers.Contains(number));

            if (string.IsNullOrWhiteSpace(summary)
                || summary.Length is < 40 or > 600
                || summary.Contains('%')
                || summary.IndexOfAny(['₹', '$', '€', '£', '¥']) >= 0
                || summary.Contains("confidence", StringComparison.OrdinalIgnoreCase)
                || summary.Contains("percent", StringComparison.OrdinalIgnoreCase)
                || summary.Contains("AI ", StringComparison.OrdinalIgnoreCase)
                || ungrounded is not null)
            {
                logger.LogDebug(
                    "AI fit explanation was rejected by grounding validation (length {Length}, ungrounded '{Ungrounded}'); deterministic summary kept.",
                    summary?.Length ?? 0,
                    ungrounded ?? "none");
                return null;
            }

            return summary;
        }
        catch (JsonException)
        {
            logger.LogDebug("AI fit explanation was not valid JSON; deterministic summary kept.");
            return null;
        }
        catch (InvalidOperationException)
        {
            logger.LogDebug("AI fit explanation JSON was not in the expected shape; deterministic summary kept.");
            return null;
        }
    }

    private const string ExplanationPrompt =
        "You are a precise product-fit adviser. You receive one product's recorded facts, the shopper's " +
        "answers, and the backend's checks. Write a short explanation of the result. Return JSON only: " +
        "{\"summary\":string}. Rules: " +
        "1. Use only the supplied checks and recorded facts. Never invent a specification, price, availability or compatibility. " +
        "2. If a fact is missing, say the catalogue does not record it; never assume it is false. " +
        "3. You may quote a recorded value exactly as supplied, but never introduce a number, percentage, count or currency symbol that is not in the supplied facts. " +
        "4. Do not mention AI, confidence, scores or match percentages. " +
        "5. Say what fits, what does not, and what could not be checked, in 2 to 4 sentences under 600 characters. " +
        "Your entire reply must start with { and end with }.";

    [GeneratedRegex(@"-?\d+(?:[.,]\d+)?")]
    private static partial Regex NumberPattern();

    private static string NormaliseNumber(string value)
    {
        var cleaned = value.TrimEnd('.', ',', '%');

        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed.ToString("0.####", CultureInfo.InvariantCulture)
            : cleaned;
    }

    private static IReadOnlyList<FitRule> RulesFor(string categoryCode) => categoryCode switch
    {
        "laptops" => LaptopRules,
        "monitors" => MonitorRules,
        "headphones" => HeadphoneRules,
        _ => throw new ArgumentException(
            $"Single-product fit guidance is not available for '{categoryCode}' yet.")
    };

    private static readonly IReadOnlyList<FitRule> LaptopRules =
    [
        new(
            new ProductFitQuestion(
                "ram",
                "How much memory do you need?",
                "single",
                [
                    new("min_8", "At least 8 GB"),
                    new("min_16", "At least 16 GB"),
                    new("min_32", "At least 32 GB"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Memory (RAM).",
                Weight: 0.25m),
            EvaluateMinimumSpec("ram_gb", "Memory (RAM)")),
        new(
            new ProductFitQuestion(
                "storage",
                "How much storage do you need?",
                "single",
                [
                    new("min_256", "At least 256 GB"),
                    new("min_512", "At least 512 GB"),
                    new("min_1024", "At least 1 TB"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Storage.",
                Weight: 0.20m),
            EvaluateMinimumSpec("storage_gb", "Storage")),
        new(
            new ProductFitQuestion(
                "screen",
                "What is the smallest screen you would accept?",
                "single",
                [
                    new("min_13", "13 inches or larger"),
                    new("min_14", "14 inches or larger"),
                    new("min_15", "15 inches or larger"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Screen size.",
                Weight: 0.10m),
            EvaluateMinimumSpec("screen_inches", "Screen size")),
        new(
            new ProductFitQuestion(
                "weight",
                "Will you carry it every day?",
                "single",
                [
                    new("max_1_5kg", "Yes — under 1.5 kg"),
                    new("max_2kg", "Occasionally — under 2 kg"),
                    new("max_2_5kg", "Rarely — under 2.5 kg"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Weight (Inc. Battery).",
                Weight: 0.15m,
                IsMustHave: true),
            EvaluateMaximumWeight("Weight (Inc. Battery)")),
        new(
            new ProductFitQuestion(
                "budget",
                "What is the most you want to pay?",
                "number",
                [],
                Hint: "The recorded reference price is compared with this limit.",
                Min: 0m,
                Max: 10_000m,
                Step: 10m,
                Currency: "GBP",
                Weight: 0.30m,
                IsMustHave: true),
            EvaluateBudget())
    ];

    private static readonly IReadOnlyList<FitRule> MonitorRules =
    [
        new(
            new ProductFitQuestion(
                "resolution",
                "What resolution do you need?",
                "single",
                [
                    new("min_1920", "Full HD (1920 px wide) or higher"),
                    new("min_2560", "QHD (2560 px wide) or higher"),
                    new("min_3840", "4K (3840 px wide) or higher"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Horizontal resolution.",
                Weight: 0.25m),
            EvaluateMinimumSpec("resolution_width", "Horizontal resolution")),
        new(
            new ProductFitQuestion(
                "screen",
                "What is the smallest screen you would accept?",
                "single",
                [
                    new("min_24", "24 inches or larger"),
                    new("min_27", "27 inches or larger"),
                    new("min_32", "32 inches or larger"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Screen size.",
                Weight: 0.20m),
            EvaluateMinimumSpec("screen_inches", "Screen size")),
        new(
            new ProductFitQuestion(
                "refresh",
                "How fast should the screen refresh?",
                "single",
                [
                    new("min_75", "75 Hz or higher"),
                    new("min_144", "144 Hz or higher"),
                    new("min_240", "240 Hz or higher"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Refresh rate when the catalogue has it.",
                Weight: 0.20m),
            EvaluateMinimumSpec("refresh_hz", "Refresh rate")),
        new(
            new ProductFitQuestion(
                "panel",
                "Which panel type do you prefer?",
                "single",
                [
                    new("ips", "IPS"),
                    new("va", "VA"),
                    new("oled", "OLED"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Panel Type when the catalogue has it.",
                Weight: 0.15m),
            EvaluatePanel()),
        new(
            new ProductFitQuestion(
                "budget",
                "What is the most you want to pay?",
                "number",
                [],
                Hint: "The recorded reference price is compared with this limit.",
                Min: 0m,
                Max: 10_000m,
                Step: 10m,
                Currency: "GBP",
                Weight: 0.20m,
                IsMustHave: true),
            EvaluateBudget())
    ];

    private static readonly IReadOnlyList<FitRule> HeadphoneRules =
    [
        new(
            new ProductFitQuestion(
                "battery",
                "How much listening time do you need between charges?",
                "single",
                [
                    new("min_8", "At least 8 hours"),
                    new("min_20", "At least 20 hours"),
                    new("min_30", "At least 30 hours"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Play Time when the catalogue has it.",
                Weight: 0.25m),
            EvaluatePlayTime()),
        new(
            new ProductFitQuestion(
                "weight",
                "How light should they be?",
                "single",
                [
                    new("max_50g", "Under 50 g"),
                    new("max_150g", "Under 150 g"),
                    new("max_300g", "Under 300 g"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Recorded as Weight when the catalogue has it.",
                Weight: 0.20m),
            EvaluateMaximumWeight("Weight")),
        new(
            new ProductFitQuestion(
                "noise",
                "Do you need active noise cancelling?",
                "single",
                [
                    new("need_anc", "Yes, it is a must-have"),
                    new("nice_to_have", "Nice to have"),
                    new("not_needed", "No, not needed"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Only recorded when the catalogue states a noise-cancelling feature.",
                Weight: 0.25m,
                IsMustHave: true),
            EvaluateNoiseCancelling()),
        new(
            new ProductFitQuestion(
                "connectivity",
                "How do you want to connect them?",
                "single",
                [
                    new("wireless", "Wireless"),
                    new("wired", "Wired"),
                    new(NoPreference, "No preference")
                ],
                Hint: "Read from the recorded Connectivity and Type facts.",
                Weight: 0.10m),
            EvaluateConnectivity()),
        new(
            new ProductFitQuestion(
                "budget",
                "What is the most you want to pay?",
                "number",
                [],
                Hint: "The recorded reference price is compared with this limit.",
                Min: 0m,
                Max: 10_000m,
                Step: 10m,
                Currency: "GBP",
                Weight: 0.20m,
                IsMustHave: true),
            EvaluateBudget())
    ];

    private sealed record FitRule(ProductFitQuestion Question, Func<ProductDetail, string, FitOutcome> Evaluate);

    private sealed record FitOutcome(
        string Status,
        string Explanation,
        string? RecordedValue = null,
        string? SourceStatus = null);

    private static Func<ProductDetail, string, FitOutcome> EvaluateMinimumSpec(
        string attributeCode,
        string displayName) =>
        (product, value) =>
        {
            var threshold = Threshold(value);
            var spec = product.Specifications.FirstOrDefault(candidate =>
                string.Equals(candidate.AttributeCode, attributeCode, StringComparison.OrdinalIgnoreCase));
            var numeric = ParseDecimal(spec?.Value);

            if (spec is null || numeric is null)
            {
                return new FitOutcome(
                    Unknown,
                    $"The catalogue does not record {displayName}, so this preference cannot be checked.",
                    null,
                    SourceStatus(product, displayName));
            }

            var recorded = $"{spec.Value}{UnitSuffix(spec.Unit)}";
            var source = SourceStatus(product, displayName);

            return numeric >= threshold
                ? new FitOutcome(Fit, $"Recorded {displayName.ToLowerInvariant()} is {recorded}.", recorded, source)
                : new FitOutcome(DoesNotFit, $"Recorded {displayName.ToLowerInvariant()} is {recorded}, below your minimum.", recorded, source);
        };

    private static Func<ProductDetail, string, FitOutcome> EvaluateMaximumWeight(string factName) =>
        (product, value) =>
        {
            var limit = value switch
            {
                "max_1_5kg" => 1500m,
                "max_2kg" => 2000m,
                "max_2_5kg" => 2500m,
                "max_50g" => 50m,
                "max_150g" => 150m,
                "max_300g" => 300m,
                _ => 0m
            };

            var fact = FindFact(product, factName);
            var grams = ParseWeight(fact?.Value);

            if (grams is null)
            {
                return new FitOutcome(
                    Unknown,
                    $"The catalogue does not record the weight, so this preference cannot be checked.",
                    null,
                    SourceStatus(product, factName));
            }

            var recorded = fact!.Value!.Trim();
            var source = SourceStatus(product, factName);

            return grams <= limit
                ? new FitOutcome(Fit, $"Recorded weight is {recorded}.", recorded, source)
                : new FitOutcome(DoesNotFit, $"Recorded weight is {recorded}, above your preferred limit.", recorded, source);
        };

    private static Func<ProductDetail, string, FitOutcome> EvaluateBudget() =>
        (product, value) =>
        {
            if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var limit))
            {
                return new FitOutcome(Unknown, "The budget answer could not be read.");
            }

            if (product.ReferencePrice is not { } price)
            {
                return new FitOutcome(Unknown, "The catalogue does not record a reference price.", null, "No reference price recorded");
            }

            var recorded = $"{price.ToString("0.##", CultureInfo.InvariantCulture)} {product.CurrencyCode}";

            // Currency is never converted silently. A different recorded currency is unknown.
            if (!string.Equals(product.CurrencyCode, "GBP", StringComparison.OrdinalIgnoreCase))
            {
                return new FitOutcome(
                    Unknown,
                    $"The recorded price is in {product.CurrencyCode}; it cannot be compared with a GBP limit without a conversion.",
                    recorded,
                    "Recorded in a different currency");
            }

            return price <= limit
                ? new FitOutcome(Fit, $"Recorded reference price is {recorded}, within your limit.", recorded, "Recorded catalogue reference price")
                : new FitOutcome(DoesNotFit, $"Recorded reference price is {recorded}, above your limit.", recorded, "Recorded catalogue reference price");
        };

    private static Func<ProductDetail, string, FitOutcome> EvaluatePanel() =>
        (product, value) =>
        {
            var fact = FindFact(product, "Panel Type");
            var recorded = fact?.Value?.Trim();

            if (string.IsNullOrWhiteSpace(recorded))
            {
                return new FitOutcome(Unknown, "The catalogue does not record a panel type, so this preference cannot be checked.", null, "Not recorded");
            }

            var source = SourceStatus(product, "Panel Type");
            var expected = value.ToUpperInvariant();

            return recorded.Contains(expected, StringComparison.OrdinalIgnoreCase)
                ? new FitOutcome(Fit, $"Recorded panel type is {recorded}.", recorded, source)
                : new FitOutcome(DoesNotFit, $"Recorded panel type is {recorded}, not {expected}.", recorded, source);
        };

    private static Func<ProductDetail, string, FitOutcome> EvaluatePlayTime() =>
        (product, value) =>
        {
            var limit = value switch
            {
                "min_8" => 8m,
                "min_20" => 20m,
                "min_30" => 30m,
                _ => 0m
            };

            var fact = FindFact(product, "Play Time") ?? FindFact(product, "Battery Life");
            var hours = ParseHours(fact?.Value);

            if (hours is null)
            {
                return new FitOutcome(Unknown, "The catalogue does not record play time, so this preference cannot be checked.", null, "Not recorded");
            }

            var recorded = fact!.Value!.Trim();
            var source = SourceStatus(product, fact!.DisplayName ?? fact.FactName);

            return hours >= limit
                ? new FitOutcome(Fit, $"Recorded play time is {recorded}.", recorded, source)
                : new FitOutcome(DoesNotFit, $"Recorded play time is {recorded}, below your minimum.", recorded, source);
        };

    private static Func<ProductDetail, string, FitOutcome> EvaluateNoiseCancelling() =>
        (product, value) =>
        {
            if (value == "not_needed")
            {
                return new FitOutcome(Fit, "You said noise cancelling is not required.", null, "Your stated preference");
            }

            var fact = FindFact(product, "Noise");
            var recorded = fact?.Value?.Trim();

            if (string.IsNullOrWhiteSpace(recorded))
            {
                return new FitOutcome(
                    Unknown,
                    "The catalogue does not state whether these headphones cancel noise.",
                    null,
                    "Not recorded");
            }

            var source = SourceStatus(product, fact!.DisplayName ?? fact.FactName);
            var hasNoiseCancelling = !recorded.StartsWith("no", StringComparison.OrdinalIgnoreCase)
                && !recorded.Equals("false", StringComparison.OrdinalIgnoreCase)
                && !recorded.Equals("none", StringComparison.OrdinalIgnoreCase);

            return hasNoiseCancelling
                ? new FitOutcome(Fit, $"Recorded noise feature is {recorded}.", recorded, source)
                : new FitOutcome(DoesNotFit, $"Recorded noise feature is {recorded}.", recorded, source);
        };

    private static Func<ProductDetail, string, FitOutcome> EvaluateConnectivity() =>
        (product, value) =>
        {
            var fact = FindFact(product, "Connectivity") ?? FindFact(product, "Type");
            var recorded = fact?.Value?.Trim();

            if (string.IsNullOrWhiteSpace(recorded))
            {
                return new FitOutcome(Unknown, "The catalogue does not record connectivity, so this preference cannot be checked.", null, "Not recorded");
            }

            var source = SourceStatus(product, fact!.DisplayName ?? fact.FactName);
            var wireless = recorded.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)
                || recorded.Contains("Wireless", StringComparison.OrdinalIgnoreCase)
                || recorded.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase);
            var wired = recorded.Contains("Wired", StringComparison.OrdinalIgnoreCase)
                || recorded.Contains("3.5mm", StringComparison.OrdinalIgnoreCase)
                || recorded.Contains("USB", StringComparison.OrdinalIgnoreCase)
                || recorded.Contains("Cable", StringComparison.OrdinalIgnoreCase);

            var satisfies = value == "wireless" ? wireless : wired;

            return satisfies
                ? new FitOutcome(Fit, $"Recorded connectivity is {recorded}.", recorded, source)
                : new FitOutcome(DoesNotFit, $"Recorded connectivity is {recorded}, which does not match your choice.", recorded, source);
        };

    private static FactProvenance? FindFact(ProductDetail product, string name) =>
        product.Facts.FirstOrDefault(fact =>
            (fact.DisplayName ?? fact.FactName).Contains(name, StringComparison.OrdinalIgnoreCase)
            || fact.FactName.Contains(name, StringComparison.OrdinalIgnoreCase));

    private static string SourceStatus(ProductDetail product, string displayName)
    {
        var fact = product.Facts.FirstOrDefault(candidate =>
            string.Equals(candidate.DisplayName ?? candidate.FactName, displayName, StringComparison.OrdinalIgnoreCase));

        if (fact is null)
        {
            return "Not recorded in the catalogue";
        }

        if (fact.IsUnsourced || string.IsNullOrWhiteSpace(fact.SourceReference))
        {
            return $"Recorded without a source · {fact.VerificationStatus}";
        }

        return $"Recorded · {fact.VerificationStatus} · source recorded";
    }

    private static decimal Threshold(string value) => value switch
    {
        "min_8" => 8m,
        "min_16" => 16m,
        "min_32" => 32m,
        "min_256" => 256m,
        "min_512" => 512m,
        "min_1024" => 1024m,
        "min_13" => 13m,
        "min_14" => 14m,
        "min_15" => 15m,
        "min_24" => 24m,
        "min_27" => 27m,
        "min_75" => 75m,
        "min_144" => 144m,
        "min_240" => 240m,
        "min_1920" => 1920m,
        "min_2560" => 2560m,
        "min_3840" => 3840m,
        "min_20" => 20m,
        "min_30" => 30m,
        _ => 0m
    };

    private static decimal? ParseDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;

    private static decimal? ParseWeight(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var match = WeightPattern().Match(value);

        if (!match.Success || !decimal.TryParse(match.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        return match.Groups[2].Value.Equals("kg", StringComparison.OrdinalIgnoreCase)
            ? number * 1000m
            : number;
    }

    private static decimal? ParseHours(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var match = HoursPattern().Match(value);

        return match.Success && decimal.TryParse(match.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }

    private static string UnitSuffix(string? unit) => string.IsNullOrWhiteSpace(unit) ? string.Empty : $" {unit}";

    [GeneratedRegex(@"([\d.]+)\s*(kg|g)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WeightPattern();

    [GeneratedRegex(@"([\d.]+)\s*(?:hrs?|hours?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex HoursPattern();
}
