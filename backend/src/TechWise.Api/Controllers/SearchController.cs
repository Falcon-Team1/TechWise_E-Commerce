using Microsoft.AspNetCore.Mvc;
using TechWise.Application.Search;

namespace TechWise.Api.Controllers;

/// <summary>
/// Deterministic structured search. Natural language is interpreted by a fixed rule set, then the
/// backend validates and executes every filter. No AI provider is required for search to work.
/// </summary>
[ApiController]
[Route("api/v1/search")]
[Produces("application/json")]
public sealed class SearchController(ISearchService search) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<SearchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SearchResponse>> Search(
        [FromBody] SearchRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest();
        }

        var response = await search.SearchAsync(request, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Re-runs a search after the shopper cleared or edited the interpreted filters. Only structured
    /// requirements are accepted, so an edited interpretation still runs through typed SQL filtering
    /// and is never re-interpreted as prose.
    /// </summary>
    [HttpPost("refine")]
    [ProducesResponseType<SearchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SearchResponse>> Refine(
        [FromBody] RefineSearchRequest request,
        CancellationToken cancellationToken)
    {
        if (request?.Requirements is null)
        {
            return BadRequest();
        }

        var response = await search.RefineAsync(request, cancellationToken);
        return Ok(response);
    }

    /// <summary>Exposes the interpretation alone, so the UI can show what the backend understood.</summary>
    [HttpPost("interpret")]
    [ProducesResponseType<RequirementInterpretation>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RequirementInterpretation>> Interpret(
        [FromBody] InterpretRequest request,
        CancellationToken cancellationToken) =>
        Ok(await search.InterpretAsync(request.Text ?? string.Empty, cancellationToken));
}

public sealed record InterpretRequest(string? Text);
