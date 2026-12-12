using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Account;
using TechWise.Application.Validation;

namespace TechWise.Api.Controllers;

/// <summary>
/// Signed-in account preferences. Every value belongs to the authenticated user; there is no route
/// parameter that could address another account.
/// </summary>
[ApiController]
[Route("api/v1/me")]
[Produces("application/json")]
[RequireAccess]
public sealed class AccountController(
    IUserPreferenceService preferences,
    ICurrentUserAccessor currentUser) : ControllerBase
{
    /// <summary>
    /// Returns the stored preferences, creating the documented defaults on first access. The theme
    /// field is stored honestly: this build renders the light theme only.
    /// </summary>
    [HttpGet("preferences")]
    [ProducesResponseType<UserPreferencesView>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserPreferencesView>> GetPreferences(CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        return userId is null
            ? UnauthorizedProblem()
            : Ok(await preferences.GetAsync(userId.Value, cancellationToken));
    }

    /// <summary>Partial update: omitted fields keep their stored value. Validation is field-level.</summary>
    [HttpPut("preferences")]
    [HttpPatch("preferences")]
    [ProducesResponseType<UserPreferencesView>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserPreferencesView>> UpdatePreferences(
        [FromBody] UpdateUserPreferencesRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.GetUserId();

        if (userId is null)
        {
            return UnauthorizedProblem();
        }

        var result = await preferences.UpdateAsync(userId.Value, request, cancellationToken);

        if (result.Success)
        {
            return Ok(result.Preferences);
        }

        var failures = (result.Errors ?? new Dictionary<string, string[]>())
            .SelectMany(pair => pair.Value.Select(message => new ValidationFailure(pair.Key, "invalid", message)));

        return ApiValidation.ValidationProblem(HttpContext, ValidationResult.Invalid(failures));
    }

    private ObjectResult UnauthorizedProblem() =>
        Unauthorized(ApiProblemFactory.Create(
            HttpContext,
            StatusCodes.Status401Unauthorized,
            detail: "Authentication is required to read account preferences."));
}
