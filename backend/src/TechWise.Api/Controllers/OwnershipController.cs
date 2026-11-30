using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Ownership;

namespace TechWise.Api.Controllers;

/// <summary>
/// Ownership and lifecycle. Access is ownership-based, not role-based: a Seller role proves no
/// ownership, and an authenticated non-owner receives 403 on asset-specific reads (BR-17, BR-08).
/// </summary>
[ApiController]
[Route("api/v1/ownership")]
[Produces("application/json")]
[RequireAccess]
public sealed class OwnershipController(
    IOwnershipService ownership,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpGet("assets")]
    [ProducesResponseType<IReadOnlyList<AssetSummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssetSummary>>> GetAssets(CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        return userId is null
            ? UnauthorizedProblem()
            : Ok(await ownership.GetMyAssetsAsync(userId.Value, cancellationToken));
    }

    [HttpPost("assets")]
    [ProducesResponseType<AssetSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AssetSummary>> RegisterAsset(
        [FromBody] RegisterAssetRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await ownership.RegisterAssetAsync(userId.Value, request, cancellationToken);

        return result.Asset is null
            ? BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: result.Message,
                code: result.ErrorCode))
            : StatusCode(StatusCodes.Status201Created, result.Asset);
    }

    [HttpGet("assets/{assetId:guid}")]
    [ProducesResponseType<AssetDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssetDetail>> GetAsset(Guid assetId, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await ownership.GetAssetAsync(assetId, userId.Value, currentUser.IsAdministrator(), cancellationToken);

        return Resolve(result.Exists, result.Forbidden, result.Asset);
    }

    [HttpGet("assets/{assetId:guid}/timeline")]
    [ProducesResponseType<IReadOnlyList<LifecycleEvent>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LifecycleEvent>>> GetTimeline(Guid assetId, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await ownership.GetTimelineAsync(assetId, userId.Value, currentUser.IsAdministrator(), cancellationToken);
        return Resolve(result.Exists, result.Forbidden, result.Events);
    }

    [HttpGet("assets/{assetId:guid}/usage")]
    [ProducesResponseType<IReadOnlyList<UsageEntry>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UsageEntry>>> GetUsage(Guid assetId, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await ownership.GetUsageAsync(assetId, userId.Value, currentUser.IsAdministrator(), cancellationToken);
        return Resolve(result.Exists, result.Forbidden, result.Entries);
    }

    [HttpPost("assets/{assetId:guid}/usage")]
    [ProducesResponseType<UsageEntry>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UsageEntry>> AddUsage(
        Guid assetId,
        [FromBody] AddUsageRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var entry = await ownership.AddUsageAsync(assetId, userId.Value, request, cancellationToken);

        return entry is null
            ? StatusCode(
                StatusCodes.Status403Forbidden,
                ApiProblemFactory.Create(
                    HttpContext,
                    StatusCodes.Status403Forbidden,
                    detail: "Only the current owner can record usage for this asset.",
                    code: "ownership_required"))
            : StatusCode(StatusCodes.Status201Created, entry);
    }

    private ActionResult<T> Resolve<T>(bool exists, bool forbidden, T? payload) =>
        forbidden
            ? StatusCode(
                StatusCodes.Status403Forbidden,
                ApiProblemFactory.Create(
                    HttpContext,
                    StatusCodes.Status403Forbidden,
                    detail: "This product asset belongs to another owner.",
                    code: "ownership_required"))
            : exists
                ? Ok(payload)
                : NotFound(ApiProblemFactory.Create(
                    HttpContext,
                    StatusCodes.Status404NotFound,
                    detail: "The product asset does not exist."));

    private ObjectResult UnauthorizedProblem() =>
        Unauthorized(ApiProblemFactory.Create(
            HttpContext,
            StatusCodes.Status401Unauthorized,
            detail: "Authentication is required to perform this operation."));
}

/// <summary>Verified reviews. Submission requires a recorded ownership period for the asset.</summary>
[ApiController]
[Route("api/v1/reviews")]
[Produces("application/json")]
[RequireAccess]
public sealed class ReviewsController(
    IOwnershipService ownership,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<ReviewView>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReviewView>> Submit(
        [FromBody] SubmitReviewRequest request,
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

        var result = await ownership.SubmitReviewAsync(userId.Value, request, cancellationToken);

        if (result.Review is not null)
        {
            return StatusCode(StatusCodes.Status201Created, result.Review);
        }

        var status = result.ErrorCode switch
        {
            "ownership_required" => StatusCodes.Status403Forbidden,
            "duplicate_review" => StatusCodes.Status409Conflict,
            "asset_not_found" => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest
        };

        return StatusCode(status, ApiProblemFactory.Create(
            HttpContext,
            status,
            detail: result.Message,
            code: result.ErrorCode));
    }
}
