using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Decision;

namespace TechWise.Api.Controllers;

/// <summary>
/// Deterministic purchase decision engine. Authentication is required because a decision run is a
/// user action, and every score is computed by the backend from stored facts.
/// </summary>
[ApiController]
[Route("api/v1/decision")]
[Produces("application/json")]
[RequireAccess]
public sealed class DecisionController(
    IDecisionService decision,
    IDecisionInterviewService interview,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    /// <summary>
    /// Contextual interview used by the Compare experience. Questions are built by the backend from
    /// the selected category; a configured AI provider may reword them but cannot add questions.
    /// </summary>
    [HttpPost("interview")]
    [ProducesResponseType<InterviewPlan>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<InterviewPlan>> Interview(
        [FromBody] InterviewRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await interview.GetPlanAsync(request, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: exception.Message,
                code: "invalid_interview_request"));
        }
    }

    /// <summary>
    /// Maps interview answers to validated weights, runs the existing deterministic engine, and
    /// returns its scores with an optional AI explanation that was checked against those facts.
    /// </summary>
    [HttpPost("recommend")]
    [ProducesResponseType<RecommendationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<RecommendationResult>> Recommend(
        [FromBody] RecommendationRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return Unauthorized(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                detail: "Authentication is required to get a recommendation."));
        }

        try
        {
            return Ok(await interview.RecommendAsync(request, userId.Value, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: exception.Message,
                code: "invalid_recommendation_request"));
        }
    }
    [HttpPost("evaluate")]
    [ProducesResponseType<DecisionOutcome>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DecisionOutcome>> Evaluate(
        [FromBody] DecisionEvaluateRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return Unauthorized(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                detail: "Authentication is required to evaluate a decision."));
        }

        try
        {
            var outcome = await decision.EvaluateAsync(request, userId.Value, cancellationToken);
            return Ok(outcome);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: exception.Message,
                code: "invalid_decision_request"));
        }
    }
}
