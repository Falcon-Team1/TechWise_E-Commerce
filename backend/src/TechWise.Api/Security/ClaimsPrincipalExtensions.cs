using System.Security.Claims;
using TechWise.Application.Abstractions.Identity;
using TechWise.Domain.Access;

namespace TechWise.Api.Security;

/// <summary>
/// Helpers that read identity from the validated principal only. Roles come from the token, but
/// ownership is always derived from stored ownership periods — never from a role claim.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ICurrentUserAccessor currentUser)
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        var user = currentUser.GetCurrentUser();
        return user is not null && Guid.TryParse(user.UserId, out var userId) ? userId : null;
    }

    public static bool IsAdministrator(this ICurrentUserAccessor currentUser)
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        var user = currentUser.GetCurrentUser();
        return user is not null && user.Roles.Contains(AccessRole.Administrator, StringComparer.Ordinal);
    }

    public static string? GetCorrelationId(this HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Request.Headers.TryGetValue("X-Correlation-Id", out var values)
            ? values.FirstOrDefault()
            : null;
    }
}
