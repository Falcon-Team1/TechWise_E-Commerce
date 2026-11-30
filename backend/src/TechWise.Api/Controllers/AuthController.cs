using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TechWise.Api.Configuration;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Identity;
using TechWise.Application.Validation;

namespace TechWise.Api.Controllers;

/// <summary>
/// Local credential authentication. Tokens are issued by the backend only; the frontend never
/// decides identity or roles, and role membership never proves ownership of a product asset.
/// </summary>
[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting(RateLimitPolicies.Authentication)]
public sealed class AuthController(
    IIdentityService identityService,
    ICurrentUserAccessor currentUserAccessor) : ControllerBase
{
    /// <summary>Creates an account and returns an access token. Grants the Customer role.</summary>
    [HttpPost("register")]
    [ProducesResponseType<AuthToken>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthToken>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await identityService.RegisterAsync(request, cancellationToken);

        return result.Failure switch
        {
            AuthFailureKind.None => StatusCode(StatusCodes.Status201Created, result.Token),
            AuthFailureKind.ValidationFailed => ApiValidation.ValidationProblem(HttpContext, ToValidation(result)),
            AuthFailureKind.EmailAlreadyRegistered => Conflict(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status409Conflict,
                detail: result.Message,
                code: "email_already_registered")),
            _ => BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: result.Message))
        };
    }

    /// <summary>Exchanges local credentials for a JWT access token.</summary>
    [HttpPost("sign-in")]
    [ProducesResponseType<AuthToken>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AuthToken>> SignIn(
        [FromBody] SignInRequest request,
        CancellationToken cancellationToken)
    {
        var result = await identityService.SignInAsync(request, cancellationToken);

        return result.Failure switch
        {
            AuthFailureKind.None => Ok(result.Token),
            AuthFailureKind.ValidationFailed => ApiValidation.ValidationProblem(HttpContext, ToValidation(result)),
            AuthFailureKind.InvalidCredentials => Unauthorized(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                detail: result.Message,
                code: "invalid_credentials")),
            AuthFailureKind.AccountNotActive => StatusCode(
                StatusCodes.Status403Forbidden,
                ApiProblemFactory.Create(
                    HttpContext,
                    StatusCodes.Status403Forbidden,
                    detail: result.Message,
                    code: "account_inactive")),
            _ => BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: result.Message))
        };
    }

    /// <summary>Returns the authenticated principal derived from the validated token.</summary>
    [HttpGet("me")]
    [RequireAccess]
    [ProducesResponseType<AuthUser>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthUser>> Me(CancellationToken cancellationToken)
    {
        var current = currentUserAccessor.GetCurrentUser();

        if (current is null || !Guid.TryParse(current.UserId, out var userId))
        {
            return Unauthorized(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                detail: "Authentication is required to perform this operation."));
        }

        var user = await identityService.FindAsync(userId, cancellationToken);

        return user is null
            ? NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: "The account no longer exists.",
                code: "account_not_found"))
            : Ok(user);
    }

    private static ValidationResult ToValidation(AuthResult result)
    {
        if (result.Errors is null || result.Errors.Count == 0)
        {
            return ValidationResult.Invalid(new ValidationFailure("request", "invalid", result.Message ?? "The request is invalid."));
        }

        return ValidationResult.Invalid(
            result.Errors.SelectMany(pair =>
                pair.Value.Select(message => new ValidationFailure(pair.Key, "invalid", message))));
    }
}
