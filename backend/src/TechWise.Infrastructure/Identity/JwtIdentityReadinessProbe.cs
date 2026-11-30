using Microsoft.Extensions.Options;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Identity;

namespace TechWise.Infrastructure.Identity;

/// <summary>
/// Reports the JWT bearer authentication boundary. It confirms that a signing key and token
/// parameters are configured; it never returns the key or any token.
/// </summary>
public sealed class JwtIdentityReadinessProbe(IOptions<JwtOptions> options) : IIdentityReadinessProbe
{
    private readonly JwtOptions _options = options.Value;

    public IdentityReadiness Check()
    {
        var errors = _options.Validate();

        if (errors.Count > 0)
        {
            return new IdentityReadiness(
                IsConfigured: false,
                Provider: "JWT bearer",
                Detail: "JWT bearer authentication is registered but not fully configured. " + string.Join(" ", errors));
        }

        return new IdentityReadiness(
            IsConfigured: true,
            Provider: "JWT bearer",
            Detail: $"JWT bearer authentication is configured (issuer '{_options.Issuer}', access tokens valid for {_options.LifetimeMinutes} minute(s)).");
    }
}
