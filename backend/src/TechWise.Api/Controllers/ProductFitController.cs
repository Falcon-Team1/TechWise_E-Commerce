using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Application.Decision;

namespace TechWise.Api.Controllers;

/// <summary>
/// Single-product "Is this right for me?" assistance. It is intentionally usable by a guest: the
/// questions and checks are computed from public catalogue facts, and nothing is persisted. The
/// multi-product decision workspace remains authenticated.
/// </summary>
[ApiController]
[Route("api/v1/product-fit")]
[Produces("application/json")]
public sealed class ProductFitController(IProductFitService fit) : ControllerBase
{
    [HttpGet("{productId:guid}/questions")]
    [ProducesResponseType<ProductFitPlan>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductFitPlan>> Questions(
        Guid productId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await fit.GetPlanAsync(productId, cancellationToken));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "Product not found.",
                code: "product_not_found"));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: exception.Message,
                code: "fit_not_available"));
        }
    }

    [HttpPost("{productId:guid}/evaluate")]
    [ProducesResponseType<ProductFitResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductFitResult>> Evaluate(
        Guid productId,
        [FromBody] ProductFitEvaluateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await fit.EvaluateAsync(productId, request, cancellationToken));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "Product not found.",
                code: "product_not_found"));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: exception.Message,
                code: "invalid_fit_request"));
        }
    }

    [HttpPost("{productId:guid}/explain")]
    [ProducesResponseType<ProductFitExplanation>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductFitExplanation>> Explain(
        Guid productId,
        [FromBody] ProductFitEvaluateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await fit.ExplainAsync(productId, request, cancellationToken));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "Product not found.",
                code: "product_not_found"));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: exception.Message,
                code: "invalid_fit_request"));
        }
    }
}
