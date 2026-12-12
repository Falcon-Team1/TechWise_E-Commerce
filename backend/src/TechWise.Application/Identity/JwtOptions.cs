namespace TechWise.Application.Identity;

/// <summary>
/// JWT bearer authentication configuration.
/// <para>
/// The signing key is a secret. It is supplied through user secrets or the
/// <c>Jwt__SigningKey</c> environment variable and is never logged or returned by an endpoint.
/// Development may omit it, in which case the host generates an ephemeral key that is valid only
/// for the lifetime of the process.
/// </para>
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Minimum signing-key length in characters for HMAC-SHA256 (256 bits of key material).</summary>
    public const int MinimumSigningKeyLength = 32;

    public string Issuer { get; set; } = "TechWise.Api";

    public string Audience { get; set; } = "TechWise.Client";

    /// <summary>HMAC signing secret. Never logged, never returned.</summary>
    public string? SigningKey { get; set; }

    /// <summary>
    /// Access-token lifetime in minutes. Kept short because the browser holds a bearer token; the
    /// refresh token rotates and is revoked on logout, password reset, or reuse.
    /// </summary>
    public int LifetimeMinutes { get; set; } = 15;

    public bool HasSigningKey => !string.IsNullOrWhiteSpace(SigningKey);

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(Issuer))
        {
            errors.Add("Jwt:Issuer must be set.");
        }

        if (string.IsNullOrWhiteSpace(Audience))
        {
            errors.Add("Jwt:Audience must be set.");
        }

        if (!HasSigningKey)
        {
            errors.Add("Jwt:SigningKey must be supplied through user secrets or the Jwt__SigningKey environment variable.");
        }
        else if (SigningKey!.Length < MinimumSigningKeyLength)
        {
            errors.Add($"Jwt:SigningKey must be at least {MinimumSigningKeyLength} characters.");
        }

        if (LifetimeMinutes is < 1 or > 1440)
        {
            errors.Add("Jwt:LifetimeMinutes must be between 1 and 1440.");
        }

        return errors;
    }
}
