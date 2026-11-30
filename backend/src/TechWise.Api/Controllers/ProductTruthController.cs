using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.ProductTruth;
using TechWise.Domain.Access;

namespace TechWise.Api.Controllers;

/// <summary>
/// Authoritative product-truth writes. The actor comes from the authenticated token; the request
/// cannot name a producer, override verification, or set a final truth state. Every write is
/// audited by the service and every validation rule is enforced by the backend.
/// </summary>
[ApiController]
[Route("api/v1/product-truth")]
[Produces("application/json")]
[RequireAccess(AccessRole.Reviewer, AccessRole.Administrator)]
public sealed class ProductTruthController(
    IProductTruthService truth,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpPost("products/{productId:guid}/facts")]
    [ProducesResponseType<IngestFactResult>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<IngestFactResult>> IngestFact(
        Guid productId,
        [FromBody] IngestFactRequest request,
        CancellationToken cancellationToken)
    {
        var actor = currentUser.GetUserId();

        if (actor is null)
        {
            return UnauthorizedProblem();
        }

        var result = await truth.IngestFactAsync(productId, request, actor.Value, cancellationToken);

        if (!result.Success)
        {
            return WriteProblem(result);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPost("products/{productId:guid}/facts/{productFactId:guid}/conflicts")]
    [ProducesResponseType<RecordedConflictResult>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RecordedConflictResult>> RecordConflict(
        Guid productId,
        Guid productFactId,
        [FromBody] RecordConflictRequest request,
        CancellationToken cancellationToken)
    {
        var actor = currentUser.GetUserId();

        if (actor is null)
        {
            return UnauthorizedProblem();
        }

        var result = await truth.RecordConflictAsync(productId, productFactId, request, actor.Value, cancellationToken);

        if (!result.Success)
        {
            return WriteProblem(result);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    private ActionResult WriteProblem<T>(TruthWriteResult<T> result)
    {
        var status = result.ErrorCode switch
        {
            ProductTruthErrorCodes.ProductNotFound => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status422UnprocessableEntity
        };

        return StatusCode(status, ApiProblemFactory.Create(
            HttpContext,
            status,
            detail: result.Message,
            code: result.ErrorCode));
    }

    private ActionResult UnauthorizedProblem() => Unauthorized(ApiProblemFactory.Create(
        HttpContext,
        StatusCodes.Status401Unauthorized,
        detail: "Authentication is required to record product truth."));
}
