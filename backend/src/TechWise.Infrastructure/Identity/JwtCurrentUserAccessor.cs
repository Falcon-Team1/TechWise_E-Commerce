using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using TechWise.Application.Abstractions.Identity;
using TechWise.Domain.Access;

namespace TechWise.Infrastructure.Identity;

/// <summary>
/// Reads the authenticated principal from the validated JWT bearer token.
/// <para>
/// Only roles that belong to the confirmed RBAC model are surfaced, so an unexpected claim cannot
/// widen access. The accessor trusts nothing from the request body or query string.
/// </para>
/// </summary>
public sealed class JwtCurrentUserAccessor(IHttpContextAccessor httpContextAccessor) : ICurrentUserAccessor
{
    public CurrentUserContext? GetCurrentUser()
    {
        var principal = httpContextAccessor.HttpContext?.User;

        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        var displayName = principal.FindFirstValue(ClaimTypes.Name);

        var roles = principal.FindAll(ClaimTypes.Role)
            .Select(claim => claim.Value)
            .Where(AccessRole.IsDefined)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new CurrentUserContext(userId, displayName, roles);
    }
}
