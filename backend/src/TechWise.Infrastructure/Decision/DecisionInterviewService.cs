using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Decision;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Decision;

/// <summary>
/// Guided decision assistance used inside the Compare experience.
/// <para>
/// The interview is built from the recorded differences between the selected candidates: the model
/// analyses those specifications and writes the questions, while the deterministic category
/// interview remains the fallback. Scores always come from <see cref="IDecisionService"/>, never
/// from the provider, and the model's final recommendation is validated against the candidate facts
/// before it replaces the deterministic summary (implementation/06_AI_BOUNDARIES.md).
/// </para>
/// </summary>
public sealed partial class DecisionInterviewService(
    TechWiseDbContext context,
    IDecisionService decision,
    IAiInterpretationService ai,
    IAiComparisonAdvisor advisor,
    ILogger<DecisionInterviewService> logger) : IDecisionInterviewService
{
    private const string AiGenerated = "ai-assisted+deterministic-engine";
    private const string AiQuestions = "ai-assisted+spec-grounded";
    private const string AiRecommendation = "ai-assisted+llm-recommendation";
    private const string Deterministic = "deterministic-engine";

    private static readonly Dictionary<string, decimal> BaseWeights = new(StringComparer.Ordinal)
    {
        ["performance"] = 0.30m,
        ["price"] = 0.25m,
        ["battery"] = 0.15m,
        ["portability"] = 0.10m,
        ["display"] = 0.10m,
        ["value"] = 0.10m
    };

    public async Task<InterviewPlan> GetPlanAsync(
        InterviewRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var candidates = await LoadCandidatesAsync(request.CandidateProductIds, cancellationToken)
            .ConfigureAwait(false);

        var categoryCode = request.CategoryCode
            ?? candidates.Select(candidate => candidate.CategoryCode).FirstOrDefault()
            ?? "general";

        IReadOnlyList<InterviewQuestion> questions = BuildQuestions(categoryCode);
        var generatedBy = Deterministic;
        var specs = ToSpecs(candidates);

        // Primary path: let the model analyse the recorded differences and write the interview.
        if (advisor.IsConfigured && specs.Count >= 2)
        {
            // A free/quantized model occasionally returns an unusable interview. One retry is worth
            // the extra call, but a slow failed attempt is not repeated so the shopper is never left
            // waiting twice for the same failure.
            const int maxAttempts = 2;
            var attemptTimer = Stopwatch.StartNew();

            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                attemptTimer.Restart();

                var generated = await TryGenerateQuestionsAsync(categoryCode, specs, cancellationToken)
                    .ConfigureAwait(false);

                if (generated is { Count: > 0 })
                {
                    questions = generated;
                    generatedBy = AiQuestions;
                    break;
                }

                if (attempt >= maxAttempts || attemptTimer.Elapsed >= TimeSpan.FromSeconds(20))
                {
                    break;
                }

                logger.LogDebug(
                    "AI question generation attempt {Attempt} produced no usable interview; retrying once.",
                    attempt);
            }
        }

        // Secondary path: if grounded question generation failed, keep the deterministic questions
        // but still let the provider improve their wording.
        if (generatedBy == Deterministic && ai.IsConfigured && questions.Count > 0)
        {
            var reworded = await TryRewordQuestionsAsync(categoryCode, questions, candidates, cancellationToken)
                .ConfigureAwait(false);

            if (reworded is not null)
            {
                questions = reworded;
                generatedBy = AiGenerated;
            }
        }

        var contextSummary = candidates.Count == 0
            ? $"No products selected yet. Questions use the {Humanise(categoryCode)} category."
            : $"Comparing {string.Join(", ", candidates.Select(candidate => candidate.Name))} in {Humanise(categoryCode)}.";

        return new InterviewPlan(categoryCode, questions, generatedBy, contextSummary);
    }

    public async Task<RecommendationResult> RecommendAsync(
        RecommendationRequest request,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var candidateIds = request.CandidateProductIds?.Distinct().ToList() ?? [];

        if (candidateIds.Count < 2)
        {
            throw new ArgumentException("At least two candidate products are required to make a recommendation.", nameof(request));
        }

        var candidates = await LoadCandidatesAsync(candidateIds, cancellationToken).ConfigureAwait(false);
        var categoryCode = request.CategoryCode
            ?? candidates.Select(candidate => candidate.CategoryCode).FirstOrDefault()
            ?? "general";

        var answers = request.Answers ?? new Dictionary<string, AnswerValue>(StringComparer.OrdinalIgnoreCase);
        var weights = MapWeights(categoryCode, answers);
        var budget = request.BudgetMaximum ?? ReadBudget(answers);

        // The boolean answer decides whether the numeric ceiling is a hard backend constraint or
        // only context. Omitting it preserves the previous hard-ceiling behaviour.
        var budgetCap = Read(answers, "budgetCap")?.ToLowerInvariant();

        if (budgetCap == "false")
        {
            budget = null;
        }
        else if (budgetCap == "true")
        {
            budget = ReadBudget(answers) ?? request.BudgetMaximum;
        }

        var outcome = await decision.EvaluateAsync(
            new DecisionEvaluateRequest(candidateIds, weights, budget, IntentText: DescribeAnswers(answers), CandidateAssetIds: request.CandidateAssetIds),
            userId,
            cancellationToken).ConfigureAwait(false);

        // Primary path: the model interprets the answers and evaluates fit against recorded facts.
        var specs = ToSpecs(candidates);
        var questions = request.Questions is { Count: >= 3 }
            ? request.Questions
            : BuildQuestions(categoryCode);

        if (advisor.IsConfigured && specs.Count >= 2)
        {
            var recommendation = await TryRecommendAsync(
                    categoryCode,
                    specs,
                    questions,
                    answers,
                    cancellationToken)
                .ConfigureAwait(false);

            if (recommendation is not null)
            {
                var ranked = ApplyAiRecommendation(outcome, recommendation);

                return new RecommendationResult(
                    ranked,
                    weights,
                    new RecommendationExplanation(
                        recommendation.Summary,
                        recommendation.Why,
                        recommendation.TradeOffs,
                        recommendation.Alternative,
                        AiRecommendation,
                        null));
            }
        }

        // Fallback: deterministic scores and explanation, optionally polished by the provider.
        var explanation = BuildDeterministicExplanation(outcome);

        if (ai.IsConfigured)
        {
            var enhanced = await TryExplainAsync(outcome, explanation, answers, cancellationToken).ConfigureAwait(false);

            if (enhanced is not null)
            {
                explanation = enhanced;
            }
        }

        return new RecommendationResult(outcome, weights, explanation);
    }

    private async Task<IReadOnlyList<InterviewQuestion>?> TryGenerateQuestionsAsync(
        string categoryCode,
        IReadOnlyList<CandidateSpec> specs,
        CancellationToken cancellationToken)
    {
        try
        {
            return await advisor.GenerateQuestionsAsync(categoryCode, specs, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "AI question generation failed with {ExceptionType}; deterministic questions will be used.",
                exception.GetType().Name);
            return null;
        }
    }

    private async Task<AiRecommendation?> TryRecommendAsync(
        string categoryCode,
        IReadOnlyList<CandidateSpec> specs,
        IReadOnlyList<InterviewQuestion> questions,
        IReadOnlyDictionary<string, AnswerValue> answers,
        CancellationToken cancellationToken)
    {
        try
        {
            var answerMap = answers
                .Where(pair => pair.Value.NonEmpty.Count > 0)
                .ToDictionary(
                    pair => pair.Key,
                    pair => string.Join(" | ", pair.Value.NonEmpty),
                    StringComparer.OrdinalIgnoreCase);

            return await advisor
                .RecommendAsync(categoryCode, specs, questions, answerMap, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "AI recommendation failed with {ExceptionType}; deterministic recommendation will be used.",
                exception.GetType().Name);
            return null;
        }
    }

    private static DecisionOutcome ApplyAiRecommendation(DecisionOutcome outcome, AiRecommendation recommendation)
    {
        var ranked = outcome.Candidates
            .Select(candidate => new
            {
                Candidate = candidate,
                Score = Math.Clamp(recommendation.Scores.GetValueOrDefault(candidate.ProductId, 0m), 0m, 1m)
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Candidate.Price ?? decimal.MaxValue)
            .ThenBy(item => item.Candidate.ProductName, StringComparer.Ordinal)
            .Select((item, index) => item.Candidate with
            {
                Rank = index + 1,
                Score = Math.Round(item.Score, 4)
            })
            .ToList();

        var recommendedScore = Math.Round(
            Math.Clamp(recommendation.Scores.GetValueOrDefault(recommendation.ProductId, 0m), 0m, 1m),
            4);

        return outcome with
        {
            RuleVersionLabel = "llm-spec-grounded",
            Formula = "LLM evaluates fit against recorded facts and interview answers; the deterministic criterion breakdown is retained for traceability.",
            RecommendedProductId = recommendation.ProductId,
            RecommendedProductName = recommendation.ProductName,
            RecommendedScore = recommendedScore,
            Candidates = ranked,
            Notes =
            [
                ..outcome.Notes,
                $"Ranking produced by {recommendation.ProviderLabel} from the supplied facts and answers; deterministic breakdown retained."
            ]
        };
    }

    private static IReadOnlyList<CandidateSpec> ToSpecs(IReadOnlyList<CandidateContext> candidates) =>
        candidates
            .Select(candidate => new CandidateSpec(
                candidate.ProductId,
                candidate.Name,
                candidate.Brand,
                candidate.Price,
                candidate.Currency,
                candidate.CategoryCode,
                candidate.Facts))
            .ToList();

    private async Task<List<CandidateContext>> LoadCandidatesAsync(
        IReadOnlyList<Guid> candidateIds,
        CancellationToken cancellationToken)
    {
        var ids = candidateIds?.Distinct().ToList() ?? [];

        if (ids.Count == 0)
        {
            return [];
        }

        var rows = await context.Products
            .AsNoTracking()
            .Where(product => ids.Contains(product.ProductId))
            .Select(product => new
            {
                product.ProductId,
                product.Name,
                product.BrandReference,
                product.ReferencePrice,
                product.CurrencyCode,
                CategoryCode = product.Category!.CategoryCode,
                CategoryName = product.Category.Name,
                Facts = product.Facts
                    .Where(fact => !fact.IsSuperseded
                        && (fact.TextValue != null || fact.NumericValue != null))
                    .Select(fact => new
                    {
                        Name = fact.AttributeDefinition != null
                            ? fact.AttributeDefinition.DisplayName
                            : fact.FactName,
                        fact.TextValue,
                        fact.NumericValue
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .Select(row => new CandidateContext(
                row.ProductId,
                row.Name,
                row.BrandReference,
                row.ReferencePrice,
                row.CurrencyCode,
                row.CategoryCode,
                row.CategoryName,
                row.Facts
                    .Select(fact => new CandidateFact(
                        fact.Name,
                        fact.TextValue?.Trim()
                            ?? fact.NumericValue?.ToString("0.####", CultureInfo.InvariantCulture)))
                    .Where(fact => !string.IsNullOrWhiteSpace(fact.Value))
                    .DistinctBy(fact => $"{fact.Name}\u001f{fact.Value}", StringComparer.OrdinalIgnoreCase)
                    .Take(40)
                    .ToList()))
            .ToList();
    }

    private static List<InterviewQuestion> BuildQuestions(string categoryCode)
    {
        var category = categoryCode.ToLowerInvariant();
        var questions = new List<InterviewQuestion>();

        IReadOnlyList<InterviewOption> usageOptions = category switch
        {
            "laptops" =>
            [
                new("programming", "Programming and development", "Compiling, containers, long build sessions"),
                new("design", "Design and creative work", "Photo and video editing, colour work"),
                new("gaming", "Gaming", "Frame rate and graphics headroom"),
                new("study", "Study and everyday tasks", "Documents, browsing and calls"),
                new("general", "A bit of everything", "No single workload dominates")
            ],
            "smartphones" =>
            [
                new("photography", "Photography", "Camera quality matters most"),
                new("gaming", "Mobile gaming", "Sustained performance"),
                new("battery", "All-day battery", "Away from a charger"),
                new("general", "Everyday use", "Messaging, maps, social apps")
            ],
            "tablets" =>
            [
                new("study", "Study and notes", "Reading and taking notes"),
                new("design", "Drawing and design", "Stylus and colour work"),
                new("media", "Media and streaming", "Video and reading in bed"),
                new("general", "Everyday use", "Browsing, mail and calls")
            ],
            "monitors" =>
            [
                new("office", "Office and productivity", "Documents and spreadsheets"),
                new("gaming", "Gaming", "High refresh rate"),
                new("design", "Photo and video editing", "Resolution and colour"),
                new("general", "Mixed use", "A bit of everything")
            ],
            "headphones" =>
            [
                new("commute", "Commuting", "Noise isolation on the move"),
                new("gaming", "Gaming and calls", "Low latency and a clear microphone"),
                new("music", "Music listening", "Detail and tuning"),
                new("general", "Everyday listening", "Podcasts, calls and music")
            ],
            "washing_machines" =>
            [
                new("family", "A family household", "Large loads, several times a week"),
                new("small", "One or two people", "Smaller, more frequent loads"),
                new("delicates", "Delicates and programmes", "Gentle cycles and steam"),
                new("quick", "Fast turnaround", "Short cycles matter most")
            ],
            "clothing" =>
            [
                new("everyday", "Everyday wear", "Comfortable and easy to care for"),
                new("work", "Work and formal", "Smart enough for the office"),
                new("weather", "Cold or warm weather", "Season-specific"),
                new("sport", "Activity and sport", "Breathable and hard-wearing")
            ],
            "furniture" =>
            [
                new("workspace", "A workspace", "Desk or study use"),
                new("living", "A living space", "Relaxing and seating"),
                new("storage", "Storage and organisation", "Keeping things tidy"),
                new("general", "General use", "Flexible placement")
            ],
            "beauty" =>
            [
                new("skincare", "Skincare", "Daily routine"),
                new("sensitive", "Sensitive skin", "Fragrance-free and gentle"),
                new("sun", "Sun protection", "SPF coverage"),
                new("general", "Everyday care", "Simple and reliable")
            ],
            _ =>
            [
                new("performance", "Performance first", "The strongest capability"),
                new("value", "Best overall value", "A sensible balance"),
                new("price", "Lowest price", "Spending as little as possible"),
                new("general", "Everyday use", "No strong preference")
            ]
        };

        questions.Add(new InterviewQuestion(
            "usage",
            category == "general" ? "Which will you use it for?" : "Which will you use this product for?",
            InterviewQuestionKinds.Multiple,
            usageOptions,
            "Choose up to two; each choice contributes to the deterministic weighting.",
            MaxSelections: 2));

        IReadOnlyList<InterviewOption> priorities = category switch
        {
            "washing_machines" =>
            [
                new("performance", "Capacity and cycle speed", null),
                new("price", "Lowest price", null),
                new("value", "Running costs and features", null)
            ],
            "clothing" or "beauty" or "furniture" =>
            [
                new("price", "Lowest price", null),
                new("value", "Best overall value", null),
                new("performance", "Materials and build", null)
            ],
            _ =>
            [
                new("performance", "Performance", null),
                new("battery", "Battery life", null),
                new("price", "Price", null),
                new("display", "Display or sound quality", null),
                new("portability", "Portability", null)
            ]
        };

        questions.Add(new InterviewQuestion(
            "priority",
            "What matters most to you?",
            InterviewQuestionKinds.Single,
            priorities));

        if (category is "laptops" or "tablets")
        {
            questions.Add(new InterviewQuestion(
                "portability",
                "How important is carrying it around?",
                InterviewQuestionKinds.Range,
                [
                    new("0", "Not important", "It mostly stays on a desk"),
                    new("1", "Somewhat important", "Occasionally"),
                    new("2", "Very important", "It travels with me every day")
                ],
                "Move the control to match your answer; the label updates as you choose.",
                0m,
                2m,
                1m));
        }

        // Budget is intentionally not a Compare question: candidate prices must not define the
        // question flow or an allowed range. The engine still accepts an optional budget through
        // RecommendationRequest.BudgetMaximum or a caller-supplied "budget" answer.

        questions.Add(new InterviewQuestion(
            "notes",
            "Anything else this shortlist should consider?",
            InterviewQuestionKinds.Text,
            [],
            "Optional. Free text is shown as context; it never changes the deterministic score."));

        return questions;
    }

    private async Task<List<InterviewQuestion>?> TryRewordQuestionsAsync(
        string categoryCode,
        IReadOnlyList<InterviewQuestion> questions,
        IReadOnlyList<CandidateContext> candidates,
        CancellationToken cancellationToken)
    {
        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                category = Humanise(categoryCode),
                products = candidates.Select(candidate => new { candidate.Name, candidate.Brand, price = candidate.Price }),
                questions = questions.Select(question => new
                {
                    question.Id,
                    question.Prompt,
                    options = question.Options.Select(option => option.Value)
                })
            });

            const string systemPrompt =
                "You reword shopping preference questions so they feel specific to the category and products. " +
                "Return JSON only: {\"questions\":[{\"id\":string,\"prompt\":string}]}. " +
                "Keep exactly the supplied ids, never add or remove questions, never mention prices that are not in the input, " +
                "and never invent product facts. Keep each prompt under 120 characters.";

            var content = await ai.CompleteAsync(systemPrompt, payload, cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(content))
            {
                return null;
            }

            using var document = JsonDocument.Parse(AiJsonExtractor.Extract(content, "questions"));

            if (!document.RootElement.TryGetProperty("questions", out var questionsElement)
                || questionsElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var prompts = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var item in questionsElement.EnumerateArray())
            {
                if (!item.TryGetProperty("id", out var idElement)
                    || !item.TryGetProperty("prompt", out var promptElement))
                {
                    continue;
                }

                var id = idElement.GetString();
                var prompt = promptElement.GetString()?.Trim();

                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(prompt) || prompt.Length is < 8 or > 160)
                {
                    continue;
                }

                if (questions.Any(question => question.Id == id))
                {
                    prompts[id] = prompt;
                }
            }

            if (prompts.Count == 0)
            {
                return null;
            }

            return questions
                .Select(question => prompts.TryGetValue(question.Id, out var prompt)
                    ? question with { Prompt = prompt }
                    : question)
                .ToList();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            logger.LogWarning("AI question wording was rejected: {ExceptionType}.", exception.GetType().Name);
            return null;
        }
    }

    private static Dictionary<string, decimal> MapWeights(
        string categoryCode,
        IReadOnlyDictionary<string, AnswerValue> answers)
    {
        var weights = new Dictionary<string, decimal>(BaseWeights, StringComparer.Ordinal);

        void Add(string code, decimal delta)
        {
            weights[code] = Math.Max(0.01m, weights.GetValueOrDefault(code) + delta);
        }

        var priority = Read(answers, "priority")?.ToLowerInvariant();

        if (priority is not null && weights.ContainsKey(priority))
        {
            Add(priority, 0.20m);
        }

        var usages = ReadAll(answers, "usage")
            .Select(value => value.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .ToList();
        var category = categoryCode.ToLowerInvariant();

        if (usages.Count > 0)
        {
            // Multi-select answers share, rather than multiply, their influence. This keeps a
            // second workload from silently overriding the priority answer.
            var share = 1m / usages.Count;

            foreach (var usage in usages)
            {
                switch (category)
                {
                    case "laptops":
                        switch (usage)
                        {
                            case "programming": Add("performance", 0.10m * share); Add("battery", 0.08m * share); break;
                            case "design": Add("display", 0.14m * share); Add("performance", 0.10m * share); break;
                            case "gaming": Add("performance", 0.16m * share); Add("display", 0.08m * share); break;
                            case "study": Add("price", 0.10m * share); Add("battery", 0.08m * share); break;
                            case "general": Add("value", 0.10m * share); break;
                        }
                        break;
                    case "smartphones":
                        switch (usage)
                        {
                            case "photography": Add("performance", 0.10m * share); Add("display", 0.10m * share); break;
                            case "gaming": Add("performance", 0.16m * share); Add("display", 0.08m * share); break;
                            case "battery": Add("battery", 0.20m * share); break;
                            case "general": Add("value", 0.10m * share); break;
                        }
                        break;
                    case "washing_machines":
                        switch (usage)
                        {
                            case "family": Add("performance", 0.12m * share); break;
                            case "small": Add("price", 0.10m * share); break;
                            case "delicates": Add("value", 0.12m * share); break;
                            case "quick": Add("performance", 0.18m * share); break;
                        }
                        break;
                    case "tablets" or "monitors" or "headphones":
                        switch (usage)
                        {
                            case "design" or "gaming": Add("display", 0.12m * share); Add("performance", 0.08m * share); break;
                            case "media" or "music": Add("display", 0.10m * share); break;
                            case "study" or "office" or "commute": Add("value", 0.08m * share); break;
                        }
                        break;
                    default:
                        Add("value", 0.08m * share);
                        break;
                }
            }
        }

        var portability = Read(answers, "portability")?.ToLowerInvariant();

        if (decimal.TryParse(portability, NumberStyles.Number, CultureInfo.InvariantCulture, out var portabilityValue))
        {
            if (portabilityValue >= 1.5m)
            {
                Add("portability", 0.18m);
            }
            else if (portabilityValue >= 0.5m)
            {
                Add("portability", 0.08m);
            }
        }
        else
        {
            switch (portability)
            {
                case "high": Add("portability", 0.18m); break;
                case "medium": Add("portability", 0.08m); break;
            }
        }

        var total = weights.Values.Sum();

        return total <= 0
            ? new Dictionary<string, decimal>(BaseWeights, StringComparer.Ordinal)
            : weights.ToDictionary(pair => pair.Key, pair => Math.Round(pair.Value / total, 4), StringComparer.Ordinal);
    }

    private static decimal? ReadBudget(IReadOnlyDictionary<string, AnswerValue> answers)
    {
        var value = Read(answers, "budget");

        if (string.IsNullOrWhiteSpace(value) || value.Equals("any", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : null;
    }

    private static RecommendationExplanation BuildDeterministicExplanation(DecisionOutcome outcome)
    {
        var ordered = outcome.Candidates.OrderBy(candidate => candidate.Rank).ToList();
        var winner = ordered.FirstOrDefault();
        var runnerUp = ordered.Skip(1).FirstOrDefault();

        if (winner is null)
        {
            return new RecommendationExplanation(
                "The engine did not produce a ranked candidate.",
                [],
                outcome.Notes.Take(2).ToList(),
                null,
                Deterministic,
                "no ranked candidates");
        }

        var why = winner.Breakdown
            .Where(contribution => contribution.NormalisedScore is not null)
            .OrderByDescending(contribution => contribution.Contribution)
            .Take(3)
            .Select(contribution => $"{contribution.DisplayName}: {contribution.Note}")
            .ToList();

        var tradeOffs = new List<string>();

        if (runnerUp is not null)
        {
            foreach (var contribution in winner.Breakdown)
            {
                if (contribution.NormalisedScore is null)
                {
                    continue;
                }

                var other = runnerUp.Breakdown.FirstOrDefault(item => item.CriterionCode == contribution.CriterionCode);

                if (other?.NormalisedScore is { } otherScore
                    && otherScore > contribution.NormalisedScore + 0.05m)
                {
                    tradeOffs.Add($"{runnerUp.ProductName} scores higher on {contribution.DisplayName.ToLowerInvariant()}.");
                }
            }
        }

        tradeOffs.AddRange(outcome.Notes.Take(2));

        string? alternative = null;

        if (runnerUp is not null)
        {
            var strength = runnerUp.Breakdown
                .Where(contribution => contribution.NormalisedScore is not null)
                .OrderByDescending(contribution => contribution.Contribution)
                .FirstOrDefault();

            alternative = strength is null
                ? $"{runnerUp.ProductName} is the runner-up with a score of {runnerUp.Score:0.00}."
                : $"{runnerUp.ProductName} is the runner-up and leads on {strength.DisplayName.ToLowerInvariant()}.";
        }

        return new RecommendationExplanation(
            $"{winner.ProductName} is the best fit for your answers, scoring {winner.Score:0.00} on the deterministic rule {outcome.RuleVersionLabel}.",
            why.Count > 0 ? why : ["No criterion had enough recorded data to explain the score."],
            tradeOffs.Take(4).ToList(),
            alternative,
            Deterministic,
            null);
    }

    private async Task<RecommendationExplanation?> TryExplainAsync(
        DecisionOutcome outcome,
        RecommendationExplanation fallback,
        IReadOnlyDictionary<string, AnswerValue> answers,
        CancellationToken cancellationToken)
    {
        try
        {
            var winner = outcome.Candidates.OrderBy(candidate => candidate.Rank).FirstOrDefault();

            if (winner is null)
            {
                return null;
            }

            var facts = new
            {
                recommended = new { winner.ProductName, winner.Brand, score = winner.Score, price = winner.Price },
                candidates = outcome.Candidates.Select(candidate => new
                {
                    candidate.ProductName,
                    candidate.Brand,
                    score = candidate.Score,
                    candidate.Price,
                    criteria = candidate.Breakdown.Select(item => new
                    {
                        item.DisplayName,
                        item.NormalisedScore,
                        item.Note
                    })
                }),
                answers
            };

            var payload = JsonSerializer.Serialize(facts);

            const string systemPrompt =
                "You explain a recommendation that was computed by a deterministic engine. " +
                "Use only the supplied facts. Never invent prices, specifications, availability or compatibility. " +
                "Return JSON only: {\"summary\":string,\"why\":[string],\"tradeOffs\":[string],\"alternative\":string|null}. " +
                "At most 3 items in each list, each under 200 characters, summary under 300 characters. " +
                "Prices are bare numbers in the supplied facts: never add a currency symbol or a unit that is not present.";

            var content = await ai.CompleteAsync(systemPrompt, payload, cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(content))
            {
                return null;
            }

            using var document = JsonDocument.Parse(AiJsonExtractor.Extract(content, "summary", "why", "tradeOffs"));
            var root = document.RootElement;

            if (!root.TryGetProperty("summary", out var summaryElement))
            {
                return null;
            }

            var summary = summaryElement.GetString()?.Trim();

            if (string.IsNullOrWhiteSpace(summary) || summary.Length > 400)
            {
                return null;
            }

            var why = ReadStringArray(root, "why");
            var tradeOffs = ReadStringArray(root, "tradeOffs");
            var alternative = root.TryGetProperty("alternative", out var alternativeElement)
                && alternativeElement.ValueKind == JsonValueKind.String
                ? alternativeElement.GetString()
                : null;

            if (why.Count == 0)
            {
                return null;
            }

            // Numbers in the explanation must already exist in the facts passed to the provider.
            var allowed = NumberTokens(payload);

            if (ContainsInventedCurrency(summary)
                || why.Any(ContainsInventedCurrency)
                || tradeOffs.Any(ContainsInventedCurrency)
                || (alternative is not null && ContainsInventedCurrency(alternative))
                || !NumbersAreGrounded(summary, allowed)
                || why.Any(item => !NumbersAreGrounded(item, allowed))
                || tradeOffs.Any(item => !NumbersAreGrounded(item, allowed))
                || (alternative is not null && !NumbersAreGrounded(alternative, allowed)))
            {
                logger.LogWarning("AI recommendation explanation was rejected because it introduced unverified numbers.");
                return null;
            }

            return new RecommendationExplanation(
                summary,
                why,
                tradeOffs,
                string.IsNullOrWhiteSpace(alternative) ? fallback.Alternative : alternative,
                AiGenerated,
                null);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            logger.LogWarning("AI recommendation explanation was rejected: {ExceptionType}.", exception.GetType().Name);
            return null;
        }
    }

    private static List<string> ReadStringArray(JsonElement root, string name)
    {
        var values = new List<string>();

        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return values;
        }

        foreach (var item in element.EnumerateArray().Take(3))
        {
            var value = item.GetString()?.Trim();

            if (!string.IsNullOrWhiteSpace(value) && value.Length <= 240)
            {
                values.Add(value);
            }
        }

        return values;
    }

    private static bool NumbersAreGrounded(string text, IReadOnlySet<string> allowed) =>
        NumberPattern().Matches(text).All(match => allowed.Contains(NormaliseNumber(match.Value)));

    /// <summary>
    /// The fact payload carries bare prices, so a currency symbol is model invention even when the
    /// number itself is grounded. Reject the whole explanation rather than display a wrong currency.
    /// </summary>
    private static bool ContainsInventedCurrency(string text) =>
        text.IndexOfAny(['₹', '$', '€', '£', '¥']) >= 0;

    private static HashSet<string> NumberTokens(string payload) =>
        NumberPattern().Matches(payload).Select(match => NormaliseNumber(match.Value)).ToHashSet(StringComparer.Ordinal);

    private static string NormaliseNumber(string value)
    {
        var cleaned = value.TrimEnd('.', ',', '%');

        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed.ToString("0.####", CultureInfo.InvariantCulture)
            : cleaned;
    }

    private static string? Read(IReadOnlyDictionary<string, AnswerValue> answers, string key) =>
        answers.TryGetValue(key, out var value) ? value.First : null;

    private static IReadOnlyList<string> ReadAll(
        IReadOnlyDictionary<string, AnswerValue> answers,
        string key) =>
        answers.TryGetValue(key, out var value) ? value.NonEmpty : [];

    private static string DescribeAnswers(IReadOnlyDictionary<string, AnswerValue> answers)
    {
        var parts = answers
            .Select(pair => (pair.Key, Values: pair.Value.NonEmpty))
            .Where(pair => pair.Values.Count > 0)
            .Select(pair => $"{pair.Key}={string.Join("|", pair.Values)}");

        return string.Join("; ", parts);
    }

    private static string Humanise(string categoryCode) =>
        categoryCode.Replace('_', ' ').Trim();

    private static string BudgetValue(decimal value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private sealed record CandidateContext(
        Guid ProductId,
        string Name,
        string Brand,
        decimal? Price,
        string Currency,
        string CategoryCode,
        string CategoryName,
        IReadOnlyList<CandidateFact> Facts);

    [GeneratedRegex(@"-?\d+(?:[.,]\d+)?")]
    private static partial Regex NumberPattern();
}
