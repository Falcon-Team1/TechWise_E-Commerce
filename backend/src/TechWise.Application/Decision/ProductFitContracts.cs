namespace TechWise.Application.Decision;

/// <summary>One selectable answer to a single-product fit question.</summary>
public sealed record ProductFitOption(string Value, string Label);

/// <summary>
/// A question tied to the open product's category and recorded facts. The identifier and option
/// values are owned by the backend so an answer can always be mapped to a documented rule.
/// </summary>
public sealed record ProductFitQuestion(
    string Id,
    string Prompt,
    string Kind,
    IReadOnlyList<ProductFitOption> Options,
    string? Hint = null,
    decimal? Min = null,
    decimal? Max = null,
    decimal? Step = null,
    string? Unit = null,
    string? Currency = null,
    decimal Weight = 0.2m,
    bool IsMustHave = false);

/// <summary>
/// The validated question set for one product. Questions are only asked when the recorded facts
/// can answer them; the shopper is told where a fact is absent rather than shown a guessed match.
/// </summary>
public sealed record ProductFitPlan(
    Guid ProductId,
    string ProductName,
    string CategoryCode,
    decimal? Price,
    string Currency,
    IReadOnlyList<ProductFitQuestion> Questions,
    string GeneratedBy,
    string ContextSummary);

public sealed record ProductFitAnswer(string QuestionId, string Value);

public sealed record ProductFitEvaluateRequest(IReadOnlyList<ProductFitAnswer> Answers);

/// <summary>One preference checked against the recorded facts.</summary>
/// <param name="Status">`fit`, `does_not_fit`, `unknown`, or `not_applicable`.</param>
/// <param name="SourceStatus">What the catalogue records about the fact, or null when it is missing.</param>
public sealed record ProductFitCheck(
    string QuestionId,
    string Question,
    string AnswerLabel,
    string Status,
    string Explanation,
    string? RecordedValue = null,
    string? SourceStatus = null);

public sealed record ProductFitResult(
    Guid ProductId,
    string ProductName,
    bool ShowMatchPercent,
    int MatchPercent,
    string MatchLabel,
    int Answered,
    int Evaluable,
    int EvidenceCoveragePercent,
    IReadOnlyList<ProductFitCheck> Checks,
    IReadOnlyList<string> Fits,
    IReadOnlyList<string> DoesNotFit,
    IReadOnlyList<string> Unknown,
    string Summary,
    string GeneratedBy,
    string? FallbackReason = null);

/// <summary>
/// A short narrative for a completed fit check. The result itself is always computed by the
/// backend; this only upgrades the prose, and never the verdict.
/// </summary>
public sealed record ProductFitExplanation(
    Guid ProductId,
    string Summary,
    string GeneratedBy,
    string? FallbackReason = null);

/// <summary>
/// Single-product fit assistance. The backend builds and validates the question set, evaluates
/// every answer against stored facts, and labels the score as a match with stated preferences —
/// never as model confidence. An AI provider may explain the result; it never changes a check.
/// </summary>
public interface IProductFitService
{
    Task<ProductFitPlan> GetPlanAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductFitResult> EvaluateAsync(
        Guid productId,
        ProductFitEvaluateRequest request,
        CancellationToken cancellationToken = default);

    Task<ProductFitExplanation> ExplainAsync(
        Guid productId,
        ProductFitEvaluateRequest request,
        CancellationToken cancellationToken = default);
}
