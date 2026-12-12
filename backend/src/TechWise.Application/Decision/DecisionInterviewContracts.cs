namespace TechWise.Application.Decision;

/// <summary>One answer option in the guided decision interview.</summary>
public sealed record InterviewOption(string Value, string Label, string? Description = null);

/// <summary>Semantic question kinds. The UI renders from this value; it never guesses from options.</summary>
public static class InterviewQuestionKinds
{
    public const string Single = "single";
    public const string Multiple = "multiple";
    public const string Number = "number";
    public const string Range = "range";
    public const string Boolean = "boolean";
    public const string Text = "text";
}

/// <summary>
/// A contextual question. The fixed identifier lets the backend map an answer to a structured
/// preference; the provider may reword the prompt but never add or remove questions or change the
/// answer semantics.
/// </summary>
public sealed record InterviewQuestion(
    string Id,
    string Prompt,
    string Kind,
    IReadOnlyList<InterviewOption> Options,
    string? Hint = null,
    decimal? Min = null,
    decimal? Max = null,
    decimal? Step = null,
    int? MaxSelections = null);

public sealed record InterviewRequest(
    IReadOnlyList<Guid> CandidateProductIds,
    string? CategoryCode = null,
    IReadOnlyDictionary<string, AnswerValue>? PreviousAnswers = null);

public sealed record InterviewPlan(
    string CategoryCode,
    IReadOnlyList<InterviewQuestion> Questions,
    string GeneratedBy,
    string ContextSummary);

public sealed record RecommendationRequest(
    IReadOnlyList<Guid> CandidateProductIds,
    IReadOnlyDictionary<string, AnswerValue> Answers,
    decimal? BudgetMaximum = null,
    string? CategoryCode = null,
    IReadOnlyList<InterviewQuestion>? Questions = null,
    IReadOnlyList<Guid>? CandidateAssetIds = null);

public sealed record RecommendationExplanation(
    string Summary,
    IReadOnlyList<string> Why,
    IReadOnlyList<string> TradeOffs,
    string? Alternative,
    string GeneratedBy,
    string? FallbackReason);

public sealed record RecommendationResult(
    DecisionOutcome Outcome,
    IReadOnlyDictionary<string, decimal> Weights,
    RecommendationExplanation Explanation);

/// <summary>
/// Guided decision assistance used inside Compare. The interview is deterministic and
/// category-aware; an AI provider may reword questions and the final explanation, but the score is
/// always produced by <see cref="IDecisionService"/> from stored facts.
/// </summary>
public interface IDecisionInterviewService
{
    Task<InterviewPlan> GetPlanAsync(InterviewRequest request, CancellationToken cancellationToken = default);

    Task<RecommendationResult> RecommendAsync(
        RecommendationRequest request,
        Guid userId,
        CancellationToken cancellationToken = default);
}
