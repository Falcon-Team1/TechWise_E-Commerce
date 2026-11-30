using TechWise.Application.Abstractions.Identity;

namespace TechWise.Infrastructure.Identity;

/// <summary>
/// Reports that no authentication provider is installed (UD-02). It never fabricates a user,
/// session, token, or role.
/// </summary>
public sealed class UnconfiguredIdentityReadinessProbe : IIdentityReadinessProbe
{
    public IdentityReadiness Check() => new(
        IsConfigured: false,
        Provider: "Not configured",
        Detail: "No authentication provider is installed. Authentication provider selection is pending (UD-02) and is required before the authentication phase. Protected operations are denied.");
}
