namespace TechWise.Api.Configuration;

/// <summary>Named rate-limit policies applied to sensitive endpoints.</summary>
public static class RateLimitPolicies
{
    /// <summary>
    /// Credential endpoints: a fixed window per client address. This is a blunt protection against
    /// online password guessing, not a replacement for account lockout policy.
    /// </summary>
    public const string Authentication = "Authentication";
}
