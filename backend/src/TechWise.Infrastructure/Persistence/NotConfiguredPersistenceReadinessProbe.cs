using TechWise.Application.Abstractions.Persistence;
using TechWise.Application.Persistence;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Readiness probe used when <c>Persistence:Provider</c> is <c>none</c>.
/// <para>
/// SQL Server is the confirmed provider, so this probe reports the deliberate
/// persistence-disabled state rather than a pending decision. It never claims a database.
/// </para>
/// </summary>
public sealed class NotConfiguredPersistenceReadinessProbe : IPersistenceReadinessProbe
{
    public string ProviderName => PersistenceOptions.None;

    public PersistenceReadiness Check() => new(
        IsConfigured: false,
        Provider: "Not configured",
        Detail: "Persistence is disabled by configuration. Set the provider to 'sqlserver' and supply a connection string to enable the database.");
}
