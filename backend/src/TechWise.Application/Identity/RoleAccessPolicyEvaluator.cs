using TechWise.Application.Abstractions.Identity;
using TechWise.Domain.Access;

namespace TechWise.Application.Identity;

/// <summary>
/// Evaluates the confirmed RBAC model (OD-02) over an already authenticated identity.
/// Unknown role claims are ignored because only documented roles can satisfy a requirement.
/// </summary>
public sealed class RoleAccessPolicyEvaluator : IAccessPolicyEvaluator
{
    public AccessDecision Evaluate(CurrentUserContext? user, AccessRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(requirement);

        if (user is null)
        {
            return AccessDecision.RequireAuthentication();
        }

        if (requirement.AllowedRoles.Count == 0)
        {
            return AccessDecision.Allow();
        }

        var holdsRequiredRole = requirement.AllowedRoles.Any(required =>
            user.Roles.Contains(required, StringComparer.Ordinal));

        return holdsRequiredRole ? AccessDecision.Allow() : AccessDecision.Deny();
    }
}
