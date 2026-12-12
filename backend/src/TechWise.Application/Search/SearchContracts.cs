using TechWise.Application.Catalog;

namespace TechWise.Application.Search;

/// <summary>One term the deterministic parser recognised, shown to the user for transparency.</summary>
public sealed record InterpretedTerm(string Term, string Meaning);

/// <summary>
/// Result of deterministic requirement interpretation. No model is called: the parser produces a
/// structured requirement set that the backend validates and executes.
/// </summary>
public sealed record RequirementInterpretation(
    string RawText,
    StructuredRequirements Requirements,
    IReadOnlyList<InterpretedTerm> InterpretedTerms,
    bool MatchesNothing,
    bool AiInterpretationWouldHelp,
    string Explanation);

public sealed record SearchRequest(string Text, string? Sort = "relevance", int Page = 1, int PageSize = 20);

/// <summary>
/// Re-executes an existing interpretation after the shopper has cleared or edited its filters. This
/// is the same typed execution path as a normal search: the backend only accepts structured
/// requirements, never a second prose interpretation.
/// </summary>
public sealed record RefineSearchRequest(
    StructuredRequirements Requirements,
    string? Sort = "relevance",
    int Page = 1,
    int PageSize = 20,
    bool AiInterpreted = false);

/// <summary>
/// <see cref="FallbackReason"/> is present only when a deterministic fallback ran instead of the AI
/// interpreter. It lets the UI say honestly *why* the sentence was not AI-interpreted.
/// </summary>
public sealed record SearchResponse(
    RequirementInterpretation Interpretation,
    PagedResult<RankedProduct> Results,
    string ExecutedBy,
    string? FallbackReason = null,
    DiscoveryResult? Discovery = null);

public interface ISearchService
{
    Task<RequirementInterpretation> InterpretAsync(string text, CancellationToken cancellationToken = default);

    Task<SearchResponse> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default);

    Task<SearchResponse> RefineAsync(RefineSearchRequest request, CancellationToken cancellationToken = default);
}
