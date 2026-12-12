using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Account;

namespace TechWise.Api.Controllers;

/// <summary>
/// Past "Help me choose" sessions. The rows are written by the deterministic decision engine; this
/// controller only reads them back for their owner.
/// </summary>
[ApiController]
[Route("api/v1/decisions")]
[Produces("application/json")]
[RequireAccess]
public sealed class DecisionHistoryController(
    IDecisionHistoryService history,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpGet("history")]
    [ProducesResponseType<IReadOnlyList<DecisionHistorySummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<DecisionHistorySummary>>> List(CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        return userId is null
            ? UnauthorizedProblem()
            : Ok(await history.ListAsync(userId.Value, cancellationToken));
    }

    [HttpGet("history/{decisionRequestId:guid}")]
    [ProducesResponseType<DecisionHistoryDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DecisionHistoryDetail>> Get(
        Guid decisionRequestId,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var detail = await history.GetAsync(userId.Value, decisionRequestId, cancellationToken);

        return detail is null
            ? NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "The decision session was not found.",
                code: "not_found"))
            : Ok(detail);
    }

    private ObjectResult UnauthorizedProblem() =>
        Unauthorized(ApiProblemFactory.Create(
            HttpContext,
            StatusCodes.Status401Unauthorized,
            detail: "Authentication is required to read decision history."));
}
