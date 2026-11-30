using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Application.Comparison;

namespace TechWise.Api.Controllers;

/// <summary>
/// Product comparison. Values are aligned from the product truth layer, so an unrecorded fact is
/// shown as missing rather than inferred, and compatibility is reported from stored assertions.
/// </summary>
[ApiController]
[Route("api/v1/compare")]
[Produces("application/json")]
public sealed class CompareController(IComparisonService comparison) : ControllerBase
{
    /// <summary>Compares two to four products. The <c>ids</c> query accepts a comma-separated list.</summary>
    [HttpGet]
    [ProducesResponseType<ComparisonResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ComparisonResult>> Compare(
        [FromQuery] string? ids,
        CancellationToken cancellationToken)
    {
        var parsed = (ids ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => Guid.TryParse(value, out var id) ? id : Guid.Empty)
            .ToList();

        if (parsed.Count == 0 || parsed.Any(id => id == Guid.Empty))
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "Provide two to four comma-separated product identifiers in the ids query parameter.",
                code: "invalid_product_ids"));
        }

        var outcome = await comparison.CompareAsync(parsed, cancellationToken);

        if (outcome.Result is not null)
        {
            return Ok(outcome.Result);
        }

        if (outcome.ErrorCode == "product_not_found")
        {
            return NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: $"Product {outcome.MissingProductId} does not exist.",
                code: "product_not_found"));
        }

        return BadRequest(ApiProblemFactory.Create(
            HttpContext,
            StatusCodes.Status400BadRequest,
            detail: outcome.Message ?? "The comparison request is not valid.",
            code: outcome.ErrorCode ?? "invalid_comparison"));
    }
}
