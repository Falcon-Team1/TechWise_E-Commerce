using Microsoft.AspNetCore.Mvc.Filters;
using TechWise.Domain.Access;

namespace TechWise.Api.Security;

/// <summary>
/// Declares the access requirement for an operation. It names confirmed roles only; the
/// authentication provider is wired later (UD-02) and is never referenced here.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequireAccessAttribute : Attribute, IFilterMetadata
{
    /// <param name="roles">
    /// Confirmed roles, any of which satisfies the requirement. An empty list requires only an
    /// authenticated identity.
    /// </param>
    public RequireAccessAttribute(params string[] roles)
    {
        Requirement = roles.Length == 0
            ? AccessRequirement.Authenticated
            : AccessRequirement.AnyRole(roles);
    }

    public AccessRequirement Requirement { get; }
}
