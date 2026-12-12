using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Account;

namespace TechWise.Api.Controllers;

/// <summary>
/// Saved comparisons for signed-in shoppers. Anonymous compare stays entirely in the browser; this
/// surface exists so a named shortlist can be reopened later. Every read and write is scoped to the
/// authenticated user.
/// </summary>
[ApiController]
[Route("api/v1/comparisons/saved")]
[Produces("application/json")]
[RequireAccess]
public sealed class SavedComparisonsController(
    ISavedComparisonService savedComparisons,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<SavedComparisonSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SavedComparisonSummary>> Save(
        [FromBody] SaveComparisonRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await savedComparisons.SaveAsync(userId.Value, request, cancellationToken);

        return result.Success
            ? StatusCode(StatusCodes.Status201Created, result.Comparison)
            : Failure(result, StatusCodes.Status400BadRequest);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SavedComparisonSummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SavedComparisonSummary>>> List(CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        return userId is null
            ? UnauthorizedProblem()
            : Ok(await savedComparisons.ListAsync(userId.Value, cancellationToken));
    }

    [HttpGet("{savedComparisonId:guid}")]
    [ProducesResponseType<SavedComparisonSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SavedComparisonSummary>> Get(
        Guid savedComparisonId,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await savedComparisons.GetAsync(userId.Value, savedComparisonId, cancellationToken);

        return result.Success ? Ok(result.Comparison) : Failure(result, StatusCodes.Status404NotFound);
    }

    [HttpPut("{savedComparisonId:guid}")]
    [HttpPatch("{savedComparisonId:guid}")]
    [ProducesResponseType<SavedComparisonSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SavedComparisonSummary>> Rename(
        Guid savedComparisonId,
        [FromBody] RenameSavedComparisonRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await savedComparisons.RenameAsync(userId.Value, savedComparisonId, request, cancellationToken);

        if (result.Success)
        {
            return Ok(result.Comparison);
        }

        return Failure(
            result,
            result.ErrorCode == "not_found"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest);
    }

    [HttpDelete("{savedComparisonId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid savedComparisonId, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await savedComparisons.DeleteAsync(userId.Value, savedComparisonId, cancellationToken);

        return result.Success
            ? NoContent()
            : Failure(result, StatusCodes.Status404NotFound);
    }

    private ObjectResult Failure(SavedComparisonResult result, int status) =>
        StatusCode(status, ApiProblemFactory.Create(
            HttpContext,
            status,
            detail: result.Message,
            code: result.ErrorCode));

    private ObjectResult UnauthorizedProblem() =>
        Unauthorized(ApiProblemFactory.Create(
            HttpContext,
            StatusCodes.Status401Unauthorized,
            detail: "Authentication is required to use saved comparisons."));
}
