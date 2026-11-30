namespace TechWise.Application.Abstractions.Identity;

/// <summary>Identity-boundary state. Provider label only — never a secret or a token.</summary>
/// <param name="IsConfigured">Whether a real authentication provider is installed.</param>
/// <param name="Provider">Provider label, or "Not configured".</param>
/// <param name="Detail">Explanation safe to expose to operators.</param>
public sealed record IdentityReadiness(bool IsConfigured, string Provider, string Detail);

/// <summary>
/// Reports whether an authentication provider is installed.
/// <para>
/// Provider selection is pending (UD-02), so the registered implementation reports
/// <c>not_configured</c> rather than simulating an identity or a session.
/// </para>
/// </summary>
public interface IIdentityReadinessProbe
{
    IdentityReadiness Check();
}
