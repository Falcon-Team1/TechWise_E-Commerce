using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Marketplace;
using TechWise.Domain.Access;

namespace TechWise.Api.Controllers;

/// <summary>
/// Second-life marketplace. Listing state is not ownership transfer, and a transfer records no
/// payment or delivery (OD-07, UD-08).
/// </summary>
[ApiController]
[Route("api/v1/marketplace")]
[Produces("application/json")]
public sealed class MarketplaceController(
    IMarketplaceService marketplace,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpGet("listings")]
    [ProducesResponseType<IReadOnlyList<ListingSummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ListingSummary>>> GetListings(
        [FromQuery] string? categoryCode,
        [FromQuery] decimal? maxPrice,
        CancellationToken cancellationToken) =>
        Ok(await marketplace.GetMarketAsync(categoryCode, maxPrice, cancellationToken));

    [HttpGet("listings/{listingId:guid}")]
    [ProducesResponseType<ListingDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ListingDetail>> GetListing(Guid listingId, CancellationToken cancellationToken)
    {
        var canReview = User.IsInRole(AccessRole.Reviewer) || User.IsInRole(AccessRole.Administrator);
        var listing = await marketplace.GetListingAsync(listingId, currentUser.GetUserId(), canReview, cancellationToken);

        return listing is null
            ? NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "The listing does not exist or is not publicly visible."))
            : Ok(listing);
    }

    [HttpGet("my-listings")]
    [RequireAccess]
    public async Task<ActionResult<IReadOnlyList<ListingSummary>>> GetMyListings(CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        return userId is null
            ? UnauthorizedProblem()
            : Ok(await marketplace.GetMyListingsAsync(userId.Value, cancellationToken));
    }

    [HttpPost("listings")]
    [RequireAccess(AccessRole.Customer, AccessRole.Seller)]
    [ProducesResponseType<ListingSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ListingSummary>> CreateListing(
        [FromBody] CreateListingRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        return Resolve(await marketplace.CreateListingAsync(userId.Value, request, cancellationToken), StatusCodes.Status201Created);
    }

    [HttpPost("listings/{listingId:guid}/submit")]
    [RequireAccess(AccessRole.Customer, AccessRole.Seller)]
    public async Task<ActionResult<ListingSummary>> Submit(Guid listingId, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        return userId is null
            ? UnauthorizedProblem()
            : Resolve(await marketplace.SubmitListingAsync(userId.Value, listingId, cancellationToken));
    }

    [HttpPost("listings/{listingId:guid}/publish")]
    [RequireAccess(AccessRole.Customer, AccessRole.Seller)]
    public async Task<ActionResult<ListingSummary>> Publish(Guid listingId, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        return userId is null
            ? UnauthorizedProblem()
            : Resolve(await marketplace.PublishListingAsync(userId.Value, listingId, cancellationToken));
    }

    /// <summary>
    /// Changes the asking price and appends a persisted asking-price record. Only the seller may
    /// reprice, and the audit trail keeps every prior price.
    /// </summary>
    [HttpPatch("listings/{listingId:guid}/price")]
    [RequireAccess(AccessRole.Customer, AccessRole.Seller)]
    public async Task<ActionResult<ListingSummary>> UpdatePrice(
        Guid listingId,
        [FromBody] UpdateListingPriceRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        return userId is null
            ? UnauthorizedProblem()
            : Resolve(await marketplace.UpdatePriceAsync(userId.Value, listingId, request.AskingPrice, cancellationToken));
    }

    /// <summary>Records a platform condition assessment. Seller claims remain separate records.</summary>
    [HttpPost("listings/{listingId:guid}/condition")]
    [RequireAccess(AccessRole.Reviewer, AccessRole.Administrator)]
    public async Task<ActionResult<ConditionAssessmentView>> AssessCondition(
        Guid listingId,
        [FromBody] ConditionAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await marketplace.AssessConditionAsync(userId.Value, listingId, request, cancellationToken);

        return result is null
            ? BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "The listing was not found or the condition grade is not a recognised assessed grade.",
                code: "invalid_condition_assessment"))
            : Ok(result);
    }

    /// <summary>Raises a blocking condition/dispute against the listing's product asset.</summary>
    [HttpPost("listings/{listingId:guid}/blocking-conditions")]
    [RequireAccess(AccessRole.Reviewer, AccessRole.Administrator)]
    public async Task<ActionResult<BlockingConditionView>> RaiseBlockingCondition(
        Guid listingId,
        [FromBody] BlockingConditionRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await marketplace.RaiseBlockingConditionAsync(userId.Value, listingId, request, cancellationToken);

        return result is null
            ? BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "The listing was not found or the blocking condition type/description is not valid.",
                code: "invalid_blocking_condition"))
            : StatusCode(StatusCodes.Status201Created, result);
    }

    /// <summary>Resolves a blocking condition. The asset stays blocked while any other open condition exists.</summary>
    [HttpPost("blocking-conditions/{blockingConditionId:guid}/resolve")]
    [RequireAccess(AccessRole.Reviewer, AccessRole.Administrator)]
    public async Task<ActionResult<BlockingConditionView>> ResolveBlockingCondition(
        Guid blockingConditionId,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await marketplace.ResolveBlockingConditionAsync(userId.Value, blockingConditionId, cancellationToken);

        return result is null
            ? NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "The blocking condition does not exist."))
            : Ok(result);
    }

    [HttpPost("listings/{listingId:guid}/evidence")]
    [RequireAccess(AccessRole.Customer, AccessRole.Seller)]
    public async Task<ActionResult<EvidenceSummary>> SubmitEvidence(        Guid listingId,
        [FromBody] SubmitEvidenceRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var evidence = await marketplace.SubmitEvidenceAsync(userId.Value, listingId, request, cancellationToken);

        return evidence is null
            ? StatusCode(
                StatusCodes.Status403Forbidden,
                ApiProblemFactory.Create(
                    HttpContext,
                    StatusCodes.Status403Forbidden,
                    detail: "Evidence can only be submitted for your own listing with a file name, a size, and a storage reference.",
                    code: "evidence_not_accepted"))
            : StatusCode(StatusCodes.Status201Created, evidence);
    }

    [HttpGet("review-queue")]
    [RequireAccess(AccessRole.Reviewer, AccessRole.Administrator)]
    [ProducesResponseType<IReadOnlyList<ReviewQueueItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ReviewQueueItem>>> GetReviewQueue(CancellationToken cancellationToken) =>
        Ok(await marketplace.GetReviewQueueAsync(cancellationToken));

    /// <summary>
    /// Records a reviewer decision on one evidence submission. Accepted evidence is a prerequisite
    /// for an Eligible listing; the reviewer never edits the submitted file.
    /// </summary>
    [HttpPost("listings/{listingId:guid}/evidence/{evidenceSubmissionId:guid}/assessment")]
    [RequireAccess(AccessRole.Reviewer, AccessRole.Administrator)]
    public async Task<ActionResult<EvidenceSummary>> AssessEvidence(
        Guid listingId,
        Guid evidenceSubmissionId,
        [FromBody] EvidenceAssessmentRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await marketplace.AssessEvidenceAsync(
            userId.Value,
            listingId,
            evidenceSubmissionId,
            request,
            cancellationToken);

        return result is null
            ? BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "The evidence submission was not found for this listing, or the outcome is not a valid evidence outcome.",
                code: "invalid_evidence_assessment"))
            : Ok(result);
    }

    /// <summary>
    /// Runs the deterministic eligibility assessment. A reviewer triggers it; the outcome is
    /// computed from stored ownership, origin, blocking, and evidence state.
    /// </summary>
    [HttpPost("listings/{listingId:guid}/eligibility")]
    [RequireAccess(AccessRole.Reviewer, AccessRole.Administrator)]
    public async Task<ActionResult<EligibilityResult>> Assess(Guid listingId, CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        try
        {
            var result = await marketplace.AssessEligibilityAsync(userId.Value, listingId, cancellationToken);

            return result is null
                ? NotFound(ApiProblemFactory.Create(
                    HttpContext,
                    StatusCodes.Status404NotFound,
                    detail: "The listing does not exist."))
                : Ok(result);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status409Conflict,
                detail: exception.Message,
                code: "invalid_eligibility_transition"));
        }
    }

    /// <summary>
    /// Completes an already-paid marketplace order. Ownership never transfers just because this
    /// endpoint was called; the order state is validated by the service inside the transaction.
    /// </summary>
    [HttpPost("listings/{listingId:guid}/transfer")]
    [RequireAccess]
    public async Task<ActionResult<TransferResult>> Transfer(
        Guid listingId,
        [FromBody] TransferListingRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        if (request.PurchaseOrderId == Guid.Empty)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "A purchase order is required.",
                code: "purchase_order_required"));
        }

        try
        {
            var result = await marketplace.TransferOwnershipAsync(
                userId.Value,
                listingId,
                request.PurchaseOrderId,
                cancellationToken);

            return result is null
                ? NotFound(ApiProblemFactory.Create(
                    HttpContext,
                    StatusCodes.Status404NotFound,
                    detail: "The listing does not exist."))
                : Ok(result);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status409Conflict,
                detail: exception.Message,
                code: "transfer_not_allowed"));
        }
    }

    private ActionResult<ListingSummary> Resolve(ListingActionResult result, int successStatus = StatusCodes.Status200OK)
    {
        if (result.Listing is not null)
        {
            return StatusCode(successStatus, result.Listing);
        }

        var status = result.ErrorCode switch
        {
            "ownership_required" => StatusCodes.Status403Forbidden,
            "listing_not_found" => StatusCodes.Status404NotFound,
            "asset_not_found" => StatusCodes.Status404NotFound,
            "listing_already_active" => StatusCodes.Status409Conflict,
            "invalid_transition" => StatusCodes.Status409Conflict,
            "asset_blocked" => StatusCodes.Status409Conflict,
            "not_eligible" => StatusCodes.Status409Conflict,
            "resale_not_supported" => StatusCodes.Status409Conflict,
            "sealed_item_required" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };

        return StatusCode(status, ApiProblemFactory.Create(
            HttpContext,
            status,
            detail: result.Message,
            code: result.ErrorCode));
    }

    private ObjectResult UnauthorizedProblem() =>
        Unauthorized(ApiProblemFactory.Create(
            HttpContext,
            StatusCodes.Status401Unauthorized,
            detail: "Authentication is required to perform this operation."));
}
