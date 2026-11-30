namespace TechWise.Application.Abstractions.Persistence;

/// <summary>
/// Result of a persistence-readiness probe.
/// </summary>
/// <param name="IsConfigured">Whether a database provider is configured and reachable.</param>
/// <param name="Provider">Provider label (never a connection string).</param>
/// <param name="Detail">Human-readable explanation safe to expose to operators.</param>
public sealed record PersistenceReadiness(bool IsConfigured, string Provider, string Detail);

/// <summary>
/// Data-access boundary for readiness reporting only.
/// <para>
/// The physical DBMS is an open decision (UD-01 / OD-01) and MUST NOT be selected by this
/// foundation. This abstraction exists so a real implementation can be registered in a later phase
/// without changing the API or Application layers.
/// </para>
/// </summary>
public interface IPersistenceReadinessProbe
{
    /// <summary>
    /// Stable provider key reported by the installed adapter, or <c>none</c> when no adapter is
    /// installed. Composition compares it with <c>Persistence:Provider</c> so configuration can
    /// never claim a provider that has no adapter.
    /// </summary>
    string ProviderName { get; }

    PersistenceReadiness Check();
}
