using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Evidence;
using TechWise.Application.Marketplace;
using TechWise.Domain.Access;

namespace TechWise.Api.Controllers;

/// <summary>
/// Evidence file transfer. Bytes are stored in the local demo database behind
/// <see cref="IEvidenceStorage"/>; the metadata row records the storage reference, hash, and the
/// original and stored sizes. Access is decided by the backend from listing ownership or the
/// reviewer role; the browser never receives a storage path.
/// </summary>
[ApiController]
[Route("api/v1/marketplace/listings/{listingId:guid}/evidence")]
[Produces("application/json")]
public sealed class EvidenceController(
    IEvidenceStorage storage,
    IMarketplaceService marketplace,
    ICurrentUserAccessor currentUser,
    ILogger<EvidenceController> logger) : ControllerBase
{
    private const long DefaultMaxBytes = 5 * 1024 * 1024;

    [HttpPost("file")]
    [RequireAccess(AccessRole.Customer, AccessRole.Seller)]
    [RequestSizeLimit(DefaultMaxBytes + 1)]
    public async Task<ActionResult<EvidenceSummary>> Upload(
        Guid listingId,
        [FromForm] IFormFile? file,
        [FromForm] string? evidenceTypeCode,
        [FromForm] string? note,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return Unauthorized(ApiProblemFactory.Create(HttpContext, StatusCodes.Status401Unauthorized, detail: "A bearer token is required.", code: "authentication_required"));
        }

        if (file is null || file.Length == 0)
        {
            return BadRequest(ApiProblemFactory.Create(HttpContext, StatusCodes.Status400BadRequest, detail: "A non-empty file is required.", code: EvidenceStorageErrorCodes.Empty));
        }

        StoredEvidenceFile? stored;

        await using (var stream = file.OpenReadStream())
        {
            var save = await storage.SaveAsync(
                new EvidenceUpload(file.FileName, file.ContentType, file.Length, stream),
                cancellationToken);

            if (save.File is null)
            {
                var status = save.ErrorCode == EvidenceStorageErrorCodes.TooLarge
                    ? StatusCodes.Status413PayloadTooLarge
                    : StatusCodes.Status400BadRequest;

                return StatusCode(status, ApiProblemFactory.Create(
                    HttpContext,
                    status,
                    detail: save.Message,
                    code: save.ErrorCode ?? EvidenceStorageErrorCodes.UnsupportedType));
            }

            stored = save.File;
        }

        var evidence = await marketplace.SubmitEvidenceAsync(
            userId.Value,
            listingId,
            new SubmitEvidenceRequest(
                string.IsNullOrWhiteSpace(evidenceTypeCode) ? TechWise.Domain.Entities.EvidenceTypeCodes.Other : evidenceTypeCode,
                stored.FileName,
                stored.ContentType,
                stored.SizeBytes,
                stored.StorageReference,
                note,
                stored.Sha256,
                stored.OriginalSizeBytes),
            cancellationToken);

        if (evidence is null)
        {
            logger.LogWarning("Evidence upload refused for listing {ListingId} by user {UserId}.", listingId, userId);
            return StatusCode(StatusCodes.Status403Forbidden, ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status403Forbidden,
                detail: "Evidence can only be attached to your own listing.",
                code: "evidence_not_accepted"));
        }

        return StatusCode(StatusCodes.Status201Created, evidence);
    }

    [HttpGet("{evidenceId:guid}/file")]
    [RequireAccess]
    public async Task<IActionResult> Download(
        Guid listingId,
        Guid evidenceId,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return Unauthorized(ApiProblemFactory.Create(HttpContext, StatusCodes.Status401Unauthorized, detail: "A bearer token is required.", code: "authentication_required"));
        }

        var isReviewer = User.IsInRole(AccessRole.Reviewer) || User.IsInRole(AccessRole.Administrator);
        var access = await marketplace.GetEvidenceFileAsync(listingId, evidenceId, userId.Value, isReviewer, cancellationToken);

        if (access.File is null)
        {
            var status = access.ErrorCode == "forbidden" ? StatusCodes.Status403Forbidden : StatusCodes.Status404NotFound;

            return StatusCode(status, ApiProblemFactory.Create(
                HttpContext,
                status,
                detail: status == StatusCodes.Status403Forbidden
                    ? "This evidence belongs to another seller's listing."
                    : "The evidence does not exist for this listing.",
                code: access.ErrorCode ?? "evidence_not_found"));
        }

        var content = await storage.OpenReadAsync(access.File.StorageReference, cancellationToken);

        if (content is null)
        {
            return NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "The stored file is no longer available.",
                code: EvidenceStorageErrorCodes.NotFound));
        }

        return File(content.Content, content.ContentType, access.File.FileName);
    }
}
