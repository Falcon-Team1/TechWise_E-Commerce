using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Evidence;
using TechWise.Application.Marketplace;
using TechWise.Domain.Access;

namespace TechWise.Api.Controllers;

/// <summary>
/// Seller-selected public listing photos. Publication is what makes them visible to anonymous
/// visitors; ownership documents and invoices stay in the private evidence flow.
/// </summary>
[ApiController]
[Route("api/v1/marketplace/listings/{listingId:guid}/photos")]
[Produces("application/json")]
public sealed class ListingPhotoController(
    IListingPhotoService photos,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    private const long DefaultMaxBytes = 5 * 1024 * 1024;

    [HttpPost]
    [RequireAccess(AccessRole.Customer, AccessRole.Seller)]
    [RequestSizeLimit(DefaultMaxBytes + 1)]
    [ProducesResponseType<ListingPhotoSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ListingPhotoSummary>> Upload(
        Guid listingId,
        [FromForm] IFormFile? file,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return Unauthorized(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                detail: "A bearer token is required.",
                code: "authentication_required"));
        }

        if (file is null || file.Length == 0)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "A non-empty photo is required.",
                code: EvidenceStorageErrorCodes.Empty));
        }

        ListingPhotoResult result;

        await using (var stream = file.OpenReadStream())
        {
            result = await photos.AddAsync(
                userId.Value,
                listingId,
                new EvidenceUpload(file.FileName, file.ContentType, file.Length, stream),
                cancellationToken);
        }

        if (result.Photo is not null)
        {
            return StatusCode(StatusCodes.Status201Created, result.Photo);
        }

        var status = result.ErrorCode == "not_owner"
            ? StatusCodes.Status403Forbidden
            : result.ErrorCode == EvidenceStorageErrorCodes.TooLarge
                ? StatusCodes.Status413PayloadTooLarge
                : StatusCodes.Status400BadRequest;

        return StatusCode(status, ApiProblemFactory.Create(
            HttpContext,
            status,
            detail: result.Message,
            code: result.ErrorCode ?? "photo_rejected"));
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ListingPhotoSummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ListingPhotoSummary>>> List(
        Guid listingId,
        CancellationToken cancellationToken)
    {
        var isReviewer = User.IsInRole(AccessRole.Reviewer) || User.IsInRole(AccessRole.Administrator);

        return Ok(await photos.ListAsync(listingId, currentUser.GetUserId(), isReviewer, cancellationToken));
    }

    [HttpGet("{photoId:guid}/file")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> File(Guid listingId, Guid photoId, CancellationToken cancellationToken)
    {
        var isReviewer = User.IsInRole(AccessRole.Reviewer) || User.IsInRole(AccessRole.Administrator);
        var content = await photos.OpenAsync(listingId, photoId, currentUser.GetUserId(), isReviewer, cancellationToken);

        if (content is null)
        {
            return NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "The photo does not exist or is not publicly visible."));
        }

        return File(content.Content, content.ContentType, content.FileName);
    }
}
