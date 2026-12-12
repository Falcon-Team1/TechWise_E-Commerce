namespace TechWise.Application.Decision;

/// <summary>One recorded fact supplied to the comparison advisor.</summary>
public sealed record CandidateFact(string Name, string? Value);

/// <summary>
/// A comparable product with the recorded facts the advisor may use. The advisor never receives a
/// database handle and never sees facts that are not listed here; its output is checked against this
/// exact set before any part of it reaches the shopper.
/// </summary>
public sealed record CandidateSpec(
    Guid ProductId,
    string Name,
    string Brand,
    decimal? Price,
    string Currency,
    string CategoryCode,
    IReadOnlyList<CandidateFact> Facts);

/// <summary>A grounded recommendation produced by the comparison advisor.</summary>
public sealed record AiRecommendation(
    Guid ProductId,
    string ProductName,
    decimal Confidence,
    string Summary,
    IReadOnlyList<string> Why,
    IReadOnlyList<string> TradeOffs,
    string? Alternative,
    IReadOnlyDictionary<Guid, decimal> Scores,
    string ProviderLabel);

/// <summary>
/// Provider-neutral comparison advisor. Implementations generate questions from real product
/// differences and evaluate interview answers. They never compute product truth; every proposal is
/// validated by the decision service against the same recorded facts.
/// </summary>
public interface IAiComparisonAdvisor
{
    bool IsConfigured { get; }

    string ProviderName { get; }

    string ModelName { get; }

    Task<IReadOnlyList<InterviewQuestion>?> GenerateQuestionsAsync(
        string categoryCode,
        IReadOnlyList<CandidateSpec> candidates,
        CancellationToken cancellationToken = default);

    Task<AiRecommendation?> RecommendAsync(
        string categoryCode,
        IReadOnlyList<CandidateSpec> candidates,
        IReadOnlyList<InterviewQuestion> questions,
        IReadOnlyDictionary<string, string> answers,
        CancellationToken cancellationToken = default);
}
