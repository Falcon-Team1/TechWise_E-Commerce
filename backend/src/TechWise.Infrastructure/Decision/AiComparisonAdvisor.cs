using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Decision;

namespace TechWise.Infrastructure.Decision;

/// <summary>
/// LLM-driven comparison adviser. It analyses the recorded differences between the selected
/// products, writes an interview grounded in those differences, and evaluates the shopper's answers.
/// <para>
/// Every output is validated. Question ids and option values are owned by the backend, product ids
/// must belong to the supplied candidates, and any number or currency symbol in the prose must
/// already exist in the facts that were sent. A rejected answer falls back to the deterministic
/// decision engine instead of showing an ungrounded recommendation.
/// </para>
/// </summary>
public sealed partial class AiComparisonAdvisor(
    IAiInterpretationService ai,
    ILogger<AiComparisonAdvisor> logger) : IAiComparisonAdvisor
{
    private const string QuestionPrompt =
        "You are an expert product-comparison adviser. You are given products and their recorded facts only. " +
        "Analyse the real differences, then write a short, intelligent interview that helps determine which product fits the shopper. " +
        "Return JSON only, no prose, with this shape: " +
        "{\"analysis\":{\"summary\":string,\"keyDifferences\":[string]},\"questions\":[{\"id\":string,\"prompt\":string," +
        "\"kind\":\"single|multiple|boolean|text|range\",\"options\":[{\"value\":string,\"label\":string,\"description\":string|null}]," +
        "\"hint\":string|null,\"maxSelections\":number|null,\"min\":number|null,\"max\":number|null,\"step\":number|null}],\"closingNote\":string}. " +
        "Rules: " +
        "1. Ask 3 to 5 questions. Every question must be directly grounded in a real difference or a genuine trade-off between these products. " +
        "Do not ask generic questions that would apply to any product. " +
        "2. Use only the supplied facts. Never invent a specification, price, availability, rating or compatibility. " +
        "3. multiple questions need 2-4 options and maxSelections. single and boolean need 2-4 options. text and range have no options. " +
        "4. Every option value must be a short stable code using lowercase letters, digits and underscores. Keep labels under 60 characters. " +
        "5. Keep prompts under 160 characters. Do not ask for a budget: the price difference is already visible to the shopper. " +
        "6. If a fact is missing for one product, the question may ask how much that difference matters to the shopper, but must not claim the fact exists. " +
        "Your entire reply must start with { and end with }. Do not explain your reasoning, do not repeat the shape, and do not use markdown fences.";

    private const string RecommendationPrompt =
        "You are an expert product adviser. Choose between the supplied products using only their recorded facts and the shopper's interview answers. " +
        "Interpret what each answer implies about fit, weigh the real differences, and return JSON only, no prose, with this shape: " +
        "{\"recommendedProductId\":string,\"recommendedProductName\":string,\"confidence\":number," +
        "\"scores\":[{\"productId\":string,\"score\":number,\"rationale\":string}]," +
        "\"summary\":string,\"why\":[string],\"tradeOffs\":[string],\"alternative\":string|null}. " +
        "Rules: " +
        "1. recommendedProductId must be one of the supplied product ids. " +
        "2. scores must include every supplied product once, each between 0 and 1, reflecting fit to the answers rather than general quality. " +
        "3. Ground every claim in the supplied facts or answers. If a fact is missing, say so. Never invent a specification, price, availability or compatibility. " +
        "4. summary under 350 characters. why and tradeOffs have at most 4 items, each under 220 characters. alternative is short or null. " +
        "5. Quote every recorded price and specification exactly as it appears in the facts (199.99, not 200). Do not round. " +
        "Never mention scores, confidence, percentages, counts or currency symbols in the prose; those numbers are not recorded facts. " +
        "6. If the answers leave the decision genuinely close, say so and keep the scores close. " +
        "Your entire reply must start with { and end with }. Do not explain your reasoning, do not repeat the shape, and do not use markdown fences.";

    private readonly IAiInterpretationService _ai = ai ?? throw new ArgumentNullException(nameof(ai));
    private readonly ILogger<AiComparisonAdvisor> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public bool IsConfigured => _ai.IsConfigured;

    public string ProviderName => _ai.ProviderName;

    public string ModelName => _ai.ModelName;

    public async Task<IReadOnlyList<InterviewQuestion>?> GenerateQuestionsAsync(
        string categoryCode,
        IReadOnlyList<CandidateSpec> candidates,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || candidates.Count < 2)
        {
            return null;
        }

        var payload = JsonSerializer.Serialize(new
        {
            category = categoryCode,
            products = candidates.Select(ToPayload)
        });

        var content = await _ai.CompleteAsync(
                QuestionPrompt,
                payload,
                cancellationToken,
                maxTokens: 3000,
                temperature: 0.2)
            .ConfigureAwait(false);

        if (content is null)
        {
            return null;
        }

        var questions = ParseQuestions(content);

        if (questions is null)
        {
            // Only the shape outcome is logged: product specifications are fine, model prose is not.
            _logger.LogDebug(
                "AI question generation was rejected by spec-grounded validation; {ContentLength} chars returned.",
                content.Length);
        }

        return questions;
    }

    public async Task<AiRecommendation?> RecommendAsync(
        string categoryCode,
        IReadOnlyList<CandidateSpec> candidates,
        IReadOnlyList<InterviewQuestion> questions,
        IReadOnlyDictionary<string, string> answers,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || candidates.Count < 2)
        {
            return null;
        }

        var payload = JsonSerializer.Serialize(new
        {
            category = categoryCode,
            products = candidates.Select(ToPayload),
            questions = questions.Select(question => new
            {
                question.Id,
                question.Prompt,
                question.Kind,
                options = (question.Options ?? []).Select(option => new { option.Value, option.Label })
            }),
            answers
        });

        var content = await _ai.CompleteAsync(
                RecommendationPrompt,
                payload,
                cancellationToken,
                maxTokens: 3000,
                temperature: 0.2)
            .ConfigureAwait(false);

        if (content is null)
        {
            return null;
        }

        var recommendation = ParseRecommendation(content, candidates, payload, ProviderName, out var rejection);

        if (recommendation is null)
        {
            // Only the reason category is logged: the model output can quote the shopper's answers.
            _logger.LogWarning(
                "AI recommendation was rejected by grounding/validation ({Reason}); {ContentLength} chars returned.",
                rejection,
                content.Length);
        }

        return recommendation;
    }

    private static object ToPayload(CandidateSpec candidate) => new
    {
        candidate.ProductId,
        candidate.Name,
        candidate.Brand,
        price = candidate.Price,
        candidate.Currency,
        candidate.CategoryCode,
        facts = candidate.Facts.Select(fact => new { fact.Name, fact.Value })
    };

    private static IReadOnlyList<InterviewQuestion>? ParseQuestions(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(AiJsonExtractor.Extract(content, "questions"));

            if (!document.RootElement.TryGetProperty("questions", out var questionsElement)
                || questionsElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var questions = new List<InterviewQuestion>();
            var ids = new HashSet<string>(StringComparer.Ordinal);

            var index = 0;

            foreach (var item in questionsElement.EnumerateArray())
            {
                index++;

                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var id = NormaliseId(ReadString(item, "id"), index, ids);
                var prompt = ReadString(item, "prompt")?.Trim();
                var kind = ReadString(item, "kind")?.Trim().ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(prompt) || prompt.Length is < 8 or > 200)
                {
                    continue;
                }

                kind = kind switch
                {
                    "single" or "one" => InterviewQuestionKinds.Single,
                    "multiple" or "multi" => InterviewQuestionKinds.Multiple,
                    "boolean" or "yes_no" => InterviewQuestionKinds.Boolean,
                    "text" or "free_text" => InterviewQuestionKinds.Text,
                    "range" or "scale" => InterviewQuestionKinds.Range,
                    _ => null
                };

                if (kind is null)
                {
                    continue;
                }

                var options = ReadOptions(item, kind);

                if (kind is InterviewQuestionKinds.Single or InterviewQuestionKinds.Boolean
                    && options.Count is < 2 or > 4)
                {
                    continue;
                }

                if (kind == InterviewQuestionKinds.Multiple
                    && (options.Count is < 2 or > 4 || options.Select(option => option.Value).Distinct(StringComparer.Ordinal).Count() != options.Count))
                {
                    continue;
                }

                if (kind == InterviewQuestionKinds.Text)
                {
                    options = [];
                }

                decimal? min = null;
                decimal? max = null;
                decimal? step = null;

                if (kind == InterviewQuestionKinds.Range)
                {
                    min = ReadDecimal(item, "min");
                    max = ReadDecimal(item, "max");

                    if (min is null || max is null || max <= min)
                    {
                        continue;
                    }

                    var stepValue = ReadDecimal(item, "step");
                    step = stepValue is > 0 ? stepValue : 1m;
                }

                int? maxSelections = kind == InterviewQuestionKinds.Multiple
                    ? Math.Clamp(ReadInt(item, "maxSelections") ?? 2, 1, options.Count)
                    : null;

                questions.Add(new InterviewQuestion(
                    id,
                    prompt,
                    kind,
                    options,
                    ReadString(item, "hint") is { Length: <= 200 } hint ? hint.Trim() : null,
                    min,
                    max,
                    step,
                    maxSelections));
            }

            if (questions.Count is < 3 or > 5)
            {
                return null;
            }

            return questions;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static IReadOnlyList<InterviewOption> ReadOptions(JsonElement item, string kind)
    {
        if (kind is InterviewQuestionKinds.Text or InterviewQuestionKinds.Range)
        {
            return [];
        }

        if (!item.TryGetProperty("options", out var optionsElement)
            || optionsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var options = new List<InterviewOption>();

        foreach (var option in optionsElement.EnumerateArray())
        {
            var value = NormaliseOptionValue(ReadString(option, "value"));
            var label = ReadString(option, "label")?.Trim();

            if (string.IsNullOrWhiteSpace(value)
                || string.IsNullOrWhiteSpace(label)
                || label.Length > 80
                || options.Any(existing => string.Equals(existing.Value, value, StringComparison.Ordinal)))
            {
                continue;
            }

            var description = ReadString(option, "description")?.Trim();
            options.Add(new InterviewOption(
                value,
                label,
                string.IsNullOrWhiteSpace(description) || description.Length > 180 ? null : description));
        }

        return options;
    }

    private static AiRecommendation? ParseRecommendation(
        string content,
        IReadOnlyList<CandidateSpec> candidates,
        string payload,
        string providerLabel,
        out string? rejection)
    {
        rejection = null;

        try
        {
            using var document = JsonDocument.Parse(
                AiJsonExtractor.Extract(content, "recommendedProductId", "scores", "summary", "why"));
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                rejection = "root is not a JSON object";
                return null;
            }

            var recommended = ResolveCandidate(root, candidates);

            if (recommended is null)
            {
                var rawId = ReadString(root, "recommendedProductId");
                var rawName = ReadString(root, "recommendedProductName")?.Trim();
                rejection = $"recommended product is not one of the supplied candidates (id='{Clamp(rawId)}', name='{Clamp(rawName)}')";
                return null;
            }

            var summary = ReadString(root, "summary")?.Trim();

            if (string.IsNullOrWhiteSpace(summary) || summary.Length > 400)
            {
                rejection = string.IsNullOrWhiteSpace(summary)
                    ? "summary is missing"
                    : $"summary is {summary.Length} chars (limit 400)";
                return null;
            }

            var why = ReadStringArray(root, "why", 4, 240);
            var tradeOffs = ReadStringArray(root, "tradeOffs", 4, 240);

            if (why.Count == 0)
            {
                rejection = "why has no usable items";
                return null;
            }

            var scores = ReadScores(root, candidates, recommended.ProductId);
            var alternative = ReadString(root, "alternative")?.Trim();

            if (!string.IsNullOrWhiteSpace(alternative) && alternative.Length > 300)
            {
                alternative = alternative[..300];
            }

            // Numbers and currencies in prose must already exist in the facts sent to the model.
            var allowedNumbers = NumberTokens(payload);
            var texts = new[] { summary, alternative }
                .Concat(why)
                .Concat(tradeOffs)
                .Where(text => !string.IsNullOrWhiteSpace(text))
                .Select(text => text!)
                .ToList();

            if (texts.Any(ContainsCurrency))
            {
                rejection = "prose contains a currency symbol rather than a bare recorded number";
                return null;
            }

            if (texts.FirstOrDefault(text => !NumbersAreGrounded(text, allowedNumbers)) is { } ungrounded)
            {
                rejection = $"prose contains a number that is not present in the supplied facts ({UngroundedNumbers(ungrounded, allowedNumbers)})";
                return null;
            }

            var confidence = ReadDouble(root, "confidence") ?? 0.6;

            return new AiRecommendation(
                recommended.ProductId,
                recommended.Name,
                (decimal)Math.Clamp(confidence, 0, 1),
                summary,
                why,
                tradeOffs,
                string.IsNullOrWhiteSpace(alternative) ? null : alternative,
                scores,
                providerLabel);
        }
        catch (JsonException)
        {
            rejection = "response was not valid JSON";
            return null;
        }
        catch (InvalidOperationException)
        {
            rejection = "response JSON was not in the expected shape";
            return null;
        }
    }

    private static string UngroundedNumbers(string text, IReadOnlySet<string> allowed) =>
        string.Join(
            ",",
            NumberPattern().Matches(text)
                .Select(match => NormaliseNumber(match.Value))
                .Where(number => !allowed.Contains(number))
                .Distinct(StringComparer.Ordinal)
                .Take(5));

    private static CandidateSpec? ResolveCandidate(JsonElement root, IReadOnlyList<CandidateSpec> candidates)
    {
        var idText = ReadString(root, "recommendedProductId");
        var nameText = ReadString(root, "recommendedProductName")?.Trim();

        if (Guid.TryParse(idText, out var id))
        {
            var byId = candidates.FirstOrDefault(candidate => candidate.ProductId == id);

            if (byId is not null)
            {
                return byId;
            }
        }

        if (!string.IsNullOrWhiteSpace(nameText))
        {
            var exact = candidates.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, nameText, StringComparison.OrdinalIgnoreCase));

            if (exact is not null)
            {
                return exact;
            }

            // Models sometimes shorten a long catalogue name ("Apple AirPods Max 2") or append a
            // variant. Accept a partial match only when exactly one candidate matches.
            var matches = candidates
                .Where(candidate =>
                    candidate.Name.Contains(nameText, StringComparison.OrdinalIgnoreCase)
                    || nameText.Contains(candidate.Name, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 1)
            {
                return matches[0];
            }
        }

        return null;
    }

    private static string Clamp(string? value) =>
        value is null ? "(none)" : value.Length <= 80 ? value : value[..80];

    private static IReadOnlyDictionary<Guid, decimal> ReadScores(
        JsonElement root,
        IReadOnlyList<CandidateSpec> candidates,
        Guid recommendedId)
    {
        var scores = new Dictionary<Guid, decimal>();

        if (root.TryGetProperty("scores", out var scoresElement)
            && scoresElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in scoresElement.EnumerateArray())
            {
                if (!item.TryGetProperty("productId", out var idElement)
                    || !Guid.TryParse(idElement.GetString(), out var id)
                    || !candidates.Any(candidate => candidate.ProductId == id))
                {
                    continue;
                }

                var score = ReadDouble(item, "score");

                if (score is null)
                {
                    continue;
                }

                scores[id] = (decimal)Math.Clamp(score.Value, 0, 1);
            }
        }

        foreach (var candidate in candidates)
        {
            scores.TryAdd(candidate.ProductId, 0m);
        }

        if (scores.GetValueOrDefault(recommendedId) <= 0m)
        {
            scores[recommendedId] = scores.Values.DefaultIfEmpty(0m).Max() is var highest && highest > 0m
                ? Math.Min(1m, highest + 0.01m)
                : 0.6m;
        }

        return scores;
    }

    private static string NormaliseId(string? value, int index, HashSet<string> used)
    {
        var candidate = NormaliseOptionValue(value);

        if (string.IsNullOrWhiteSpace(candidate))
        {
            candidate = $"q{index}";
        }

        while (!used.Add(candidate))
        {
            candidate = $"{candidate}_{used.Count}";
        }

        return candidate;
    }

    private static string? NormaliseOptionValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var cleaned = new string(value
            .Trim()
            .ToLowerInvariant()
            .Select(character => char.IsLetterOrDigit(character) ? character : '_')
            .ToArray());

        cleaned = string.Join('_', cleaned.Split('_', StringSplitOptions.RemoveEmptyEntries));

        return cleaned.Length is > 0 and <= 48 ? cleaned : null;
    }

    private static IReadOnlyList<string> ReadStringArray(
        JsonElement root,
        string name,
        int maxItems,
        int maxLength)
    {
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return element.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()?.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value) && value!.Length <= maxLength)
            .Select(value => value!)
            .Take(maxItems)
            .ToList();
    }

    private static string? ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }

    private static decimal? ReadDecimal(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String
            && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null;
    }

    private static int? ReadInt(JsonElement element, string name) =>
        ReadDecimal(element, name) is { } value && value >= int.MinValue && value <= int.MaxValue
            ? (int)value
            : null;

    private static double? ReadDouble(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var parsed)
            ? parsed
            : null;
    }

    private static bool ContainsCurrency(string text) =>
        text.IndexOfAny(['₹', '$', '€', '£', '¥']) >= 0;

    private static bool NumbersAreGrounded(string text, IReadOnlySet<string> allowed) =>
        NumberPattern().Matches(text).All(match => IsGroundedNumber(NormaliseNumber(match.Value), allowed));

    /// <summary>
    /// A number is grounded when it appears verbatim in the supplied facts, or when it is the whole
    /// number a recorded decimal rounds to (199.99 quoted as 200). The rounding allowance is limited
    /// to values above 10 so it can never admit a small invented count or score.
    /// </summary>
    private static bool IsGroundedNumber(string number, IReadOnlySet<string> allowed)
    {
        if (allowed.Contains(number))
        {
            return true;
        }

        if (!decimal.TryParse(number, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            || Math.Abs(value) < 10m
            || value != decimal.Truncate(value))
        {
            return false;
        }

        return allowed.Any(token =>
            decimal.TryParse(token, NumberStyles.Number, CultureInfo.InvariantCulture, out var recorded)
            && Math.Abs(recorded) >= 9.5m
            && Math.Round(recorded, MidpointRounding.AwayFromZero) == value);
    }

    private static HashSet<string> NumberTokens(string payload) =>
        NumberPattern().Matches(payload)
            .Select(match => NormaliseNumber(match.Value))
            .ToHashSet(StringComparer.Ordinal);

    private static string NormaliseNumber(string value)
    {
        var cleaned = value.TrimEnd('.', ',', '%');

        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed.ToString("0.####", CultureInfo.InvariantCulture)
            : cleaned;
    }

    [GeneratedRegex(@"-?\d+(?:[.,]\d+)?")]
    private static partial Regex NumberPattern();
}
