using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Admin;
using TechWise.Domain.Access;

namespace TechWise.Api.Controllers;

/// <summary>
/// Administrative role management. There is no self-service path: the actor always comes from the
/// authenticated token, the policy requires Administrator, and no request may name the actor.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Produces("application/json")]
[RequireAccess(AccessRole.Administrator)]
public sealed class AdminController(
    IUserAdministrationService administration,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    [HttpGet("users")]
    [ProducesResponseType<IReadOnlyList<AdminUserView>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminUserView>>> ListUsers(
        [FromQuery] string? email,
        [FromQuery] int take,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(email))
        {
            var user = await administration.FindByEmailAsync(email, cancellationToken);

            return user is null
                ? NotFound(ApiProblemFactory.Create(HttpContext, StatusCodes.Status404NotFound, detail: "No user has this email.", code: "user_not_found"))
                : Ok(new[] { user });
        }

        return Ok(await administration.ListUsersAsync(take <= 0 ? 50 : take, cancellationToken));
    }

    [HttpGet("audit/role-changes")]
    [ProducesResponseType<IReadOnlyList<AdminRoleChangeAuditEntry>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminRoleChangeAuditEntry>>> ListRoleChanges(
        [FromQuery] int take,
        CancellationToken cancellationToken)
    {
        return Ok(await administration.ListRoleChangesAsync(take <= 0 ? 50 : take, cancellationToken));
    }

    [HttpPost("users/{userId:guid}/roles")]
    [ProducesResponseType<AdminUserView>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminUserView>> GrantRole(
        Guid userId,
        [FromBody] RoleChangeRequest request,
        CancellationToken cancellationToken)
    {
        var actor = currentUser.GetUserId();

        if (actor is null)
        {
            return Unauthorized(ApiProblemFactory.Create(HttpContext, StatusCodes.Status401Unauthorized, detail: "A bearer token is required.", code: "authentication_required"));
        }

        var result = await administration.GrantRoleAsync(actor.Value, userId, request.RoleCode ?? string.Empty, cancellationToken);

        return result.User is null ? ResolveFailure(result) : Ok(result.User);
    }

    [HttpDelete("users/{userId:guid}/roles/{roleCode}")]
    [ProducesResponseType<AdminUserView>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminUserView>> RevokeRole(
        Guid userId,
        string roleCode,
        CancellationToken cancellationToken)
    {
        var actor = currentUser.GetUserId();

        if (actor is null)
        {
            return Unauthorized(ApiProblemFactory.Create(HttpContext, StatusCodes.Status401Unauthorized, detail: "A bearer token is required.", code: "authentication_required"));
        }

        var result = await administration.RevokeRoleAsync(actor.Value, userId, roleCode, cancellationToken);

        return result.User is null ? ResolveFailure(result) : Ok(result.User);
    }

    private ActionResult<AdminUserView> ResolveFailure(RoleChangeResult result)
    {
        var status = result.ErrorCode switch
        {
            RoleChangeErrorCodes.UserNotFound or RoleChangeErrorCodes.RoleNotFound => StatusCodes.Status404NotFound,
            RoleChangeErrorCodes.AlreadyAssigned or RoleChangeErrorCodes.NotAssigned
                or RoleChangeErrorCodes.SelfEscalation or RoleChangeErrorCodes.LastAdministrator => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };

        return StatusCode(status, ApiProblemFactory.Create(
            HttpContext,
            status,
            detail: result.Message,
            code: result.ErrorCode ?? "role_change_refused"));
    }
}

public sealed record RoleChangeRequest(string? RoleCode);
