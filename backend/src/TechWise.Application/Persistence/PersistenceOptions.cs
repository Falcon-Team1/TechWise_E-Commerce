namespace TechWise.Application.Persistence;

/// <summary>
/// Persistence configuration contract.
/// <para>
/// <c>Persistence:Provider</c> selects the installed adapter and <c>Persistence:ConnectionString</c>
/// carries the secret. The connection string comes from user secrets or an environment variable
/// (<c>Persistence__ConnectionString</c>) and is never logged or returned by an endpoint.
/// </para>
/// </summary>
public sealed class PersistenceOptions
{
    public const string SectionName = "Persistence";

    /// <summary>Provider key meaning "no persistence adapter is installed".</summary>
    public const string None = "none";

    /// <summary>Provider key for the confirmed SQL Server adapter.</summary>
    public const string SqlServer = "sqlserver";

    /// <summary>Provider key. <c>none</c> disables persistence.</summary>
    public string Provider { get; set; } = None;

    /// <summary>
    /// Provider connection string. This is a secret: it must come from user secrets or an
    /// environment variable, is never logged, and is never returned by an endpoint.
    /// </summary>
    public string? ConnectionString { get; set; }

    public bool IsProviderSelected => !IsNone(Provider);

    public static bool IsNone(string? provider) =>
        string.IsNullOrWhiteSpace(provider)
        || string.Equals(provider.Trim(), None, StringComparison.OrdinalIgnoreCase);

    public static bool IsSqlServer(string? provider) =>
        !string.IsNullOrWhiteSpace(provider)
        && string.Equals(provider.Trim(), SqlServer, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Validates configuration shape only. Connectivity is a runtime readiness concern and is
    /// never assumed at startup. Messages never contain the connection string value.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(Provider))
        {
            errors.Add($"Persistence:Provider must be set. Use '{None}' to disable persistence, or '{SqlServer}' for SQL Server.");
        }
        else if (IsProviderSelected && string.IsNullOrWhiteSpace(ConnectionString))
        {
            errors.Add(
                $"Persistence:Provider is '{Provider.Trim()}' but Persistence:ConnectionString is empty. "
                + "Supply the connection string through user secrets or the Persistence__ConnectionString environment variable.");
        }
        else if (!IsProviderSelected && !string.IsNullOrWhiteSpace(ConnectionString))
        {
            errors.Add(
                $"Persistence:ConnectionString is set while Persistence:Provider is '{None}'. "
                + "Remove the secret, or set Persistence:Provider to a registered adapter.");
        }

        return errors;
    }
}
