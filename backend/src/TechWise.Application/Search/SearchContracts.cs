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

public sealed record SearchResponse(
    RequirementInterpretation Interpretation,
    PagedResult<RankedProduct> Results,
    string ExecutedBy);

public interface ISearchService
{
    Task<RequirementInterpretation> InterpretAsync(string text, CancellationToken cancellationToken = default);

    Task<SearchResponse> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default);
}
