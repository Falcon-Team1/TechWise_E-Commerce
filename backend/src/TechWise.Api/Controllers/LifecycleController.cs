using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Lifecycle;

namespace TechWise.Api.Controllers;

/// <summary>
/// Buy vs Upgrade vs Resell vs Retain. The comparison is deterministic and returns its assumptions
/// alongside the recommendation.
/// </summary>
[ApiController]
[Route("api/v1/lifecycle")]
[Produces("application/json")]
[RequireAccess]
public sealed class LifecycleController(
    ILifecycleAdvisorService advisor,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpPost("advise")]
    [ProducesResponseType<LifecycleAdvice>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LifecycleAdvice>> Advise(
        [FromBody] LifecycleAdviceRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return Unauthorized(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                detail: "Authentication is required to perform this operation."));
        }

        var advice = await advisor.AdviseAsync(userId.Value, request, cancellationToken);

        return advice is null
            ? StatusCode(
                StatusCodes.Status403Forbidden,
                ApiProblemFactory.Create(
                    HttpContext,
                    StatusCodes.Status403Forbidden,
                    detail: "Lifecycle advice requires an asset you currently own.",
                    code: "ownership_required"))
            : Ok(advice);
    }
}
