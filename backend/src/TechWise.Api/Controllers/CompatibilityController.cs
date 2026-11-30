using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Application.Compatibility;

namespace TechWise.Api.Controllers;

/// <summary>
/// Directional compatibility evaluation. Unknown is returned as a first-class outcome, never as a
/// 404 and never as incompatibility.
/// </summary>
[ApiController]
[Route("api/v1/compatibility")]
[Produces("application/json")]
public sealed class CompatibilityController(ICompatibilityService compatibility) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<CompatibilityVerdict>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CompatibilityVerdict>> Evaluate(
        [FromQuery] Guid subjectProductId,
        [FromQuery] Guid targetProductId,
        [FromQuery] string? relationshipType,
        CancellationToken cancellationToken)
    {
        if (subjectProductId == Guid.Empty || targetProductId == Guid.Empty)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "Both subjectProductId and targetProductId are required."));
        }

        var verdict = await compatibility.EvaluateAsync(subjectProductId, targetProductId, relationshipType, cancellationToken);

        return verdict is null
            ? NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "One or both products do not exist."))
            : Ok(verdict);
    }

    [HttpGet("product/{productId:guid}")]
    [ProducesResponseType<IReadOnlyList<CompatibilityVerdict>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CompatibilityVerdict>>> ForProduct(
        Guid productId,
        CancellationToken cancellationToken) =>
        Ok(await compatibility.GetAssertionsAsync(productId, cancellationToken));
}
