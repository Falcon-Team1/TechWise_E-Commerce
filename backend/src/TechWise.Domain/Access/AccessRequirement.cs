namespace TechWise.Domain.Access;

/// <summary>
/// Provider-neutral access requirement. It names confirmed roles only — never a token format,
/// claim type, identity provider, or permission catalogue (OD-02 defers those).
/// </summary>
public sealed record AccessRequirement
{
    private AccessRequirement(IReadOnlyCollection<string> allowedRoles) => AllowedRoles = allowedRoles;

    /// <summary>Any authenticated identity, regardless of role.</summary>
    public static AccessRequirement Authenticated { get; } = new(Array.Empty<string>());

    /// <summary>
    /// At least one of the given roles. Multiple roles are permitted (OD-02 design rule 3).
    /// </summary>
    /// <exception cref="ArgumentException">A role is not part of the confirmed RBAC model.</exception>
    public static AccessRequirement AnyRole(params string[] roles)
    {
        ArgumentNullException.ThrowIfNull(roles);

        if (roles.Length == 0)
        {
            throw new ArgumentException("At least one role is required.", nameof(roles));
        }

        var unknown = roles.Where(role => !AccessRole.IsDefined(role)).ToArray();

        if (unknown.Length > 0)
        {
            throw new ArgumentException(
                $"Unknown role(s): {string.Join(", ", unknown)}. Only the confirmed roles "
                + $"{string.Join(", ", AccessRole.All)} may be used.",
                nameof(roles));
        }

        return new AccessRequirement(
            roles.Select(role => role.Trim()).Distinct(StringComparer.Ordinal).ToArray());
    }

    /// <summary>Empty means "any authenticated identity".</summary>
    public IReadOnlyCollection<string> AllowedRoles { get; }
}
