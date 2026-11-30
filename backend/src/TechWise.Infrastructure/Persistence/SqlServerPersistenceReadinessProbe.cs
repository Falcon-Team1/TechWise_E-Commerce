using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Persistence;
using TechWise.Application.Persistence;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Provider-backed persistence readiness probe.
/// <para>
/// Configuration shape is validated at startup; this probe answers the runtime question: can the
/// configured database actually be reached, and is the schema current? It never reports ready on
/// configuration alone, and its messages never contain the connection string.
/// </para>
/// </summary>
public sealed class SqlServerPersistenceReadinessProbe(
    IDbContextFactory<TechWiseDbContext> contextFactory,
    ILogger<SqlServerPersistenceReadinessProbe> logger) : IPersistenceReadinessProbe
{
    public string ProviderName => PersistenceOptions.SqlServer;

    public PersistenceReadiness Check()
    {
        try
        {
            using var context = contextFactory.CreateDbContext();

            if (!context.Database.CanConnect())
            {
                return new PersistenceReadiness(
                    IsConfigured: false,
                    Provider: "SQL Server",
                    Detail: "The configured SQL Server database is not reachable. Check the server, the database name, and the credentials supplied through configuration.");
            }

            var pending = context.Database.GetPendingMigrations().ToArray();

            if (pending.Length > 0)
            {
                return new PersistenceReadiness(
                    IsConfigured: false,
                    Provider: "SQL Server",
                    Detail: $"The database is reachable but {pending.Length} migration(s) are pending. Apply migrations before serving business traffic.");
            }

            return new PersistenceReadiness(
                IsConfigured: true,
                Provider: "SQL Server",
                Detail: "SQL Server is reachable and the schema is current.");
        }
        catch (Exception exception)
        {
            // Log the exception type and message only. A connection string can appear inside a
            // provider exception message, so it is never echoed to the response.
            logger.LogWarning(
                exception,
                "Persistence readiness probe failed with {ExceptionType}.",
                exception.GetType().Name);

            return new PersistenceReadiness(
                IsConfigured: false,
                Provider: "SQL Server",
                Detail: "The configured SQL Server database could not be reached. See server logs for the failure type.");
        }
    }
}
