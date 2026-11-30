namespace TechWise.Application.Audit;

/// <summary>
/// Guards audit metadata against secrets and unnecessary sensitive values. Every audit sink
/// applies it, so a careless caller cannot write a credential into a log or a future audit table.
/// </summary>
public static class AuditMetadataPolicy
{
    private static readonly string[] SensitiveFragments =
    [
        "password",
        "passwd",
        "secret",
        "token",
        "apikey",
        "connectionstring",
        "authorization",
        "cookie",
        "credential",
        "sessionid",
        "ssn",
        "cardnumber"
    ];

    private static readonly IReadOnlyDictionary<string, string> Empty =
        new Dictionary<string, string>(0);

    public static bool IsSensitiveKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return true;
        }

        var normalized = key.Replace("-", string.Empty).Replace("_", string.Empty);

        return SensitiveFragments.Any(fragment =>
            normalized.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Returns only non-sensitive metadata entries. Values are never inspected or logged.</summary>
    public static IReadOnlyDictionary<string, string> Sanitize(
        IReadOnlyDictionary<string, string>? metadata)
    {
        if (metadata is null || metadata.Count == 0)
        {
            return Empty;
        }

        var safe = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, value) in metadata)
        {
            if (!IsSensitiveKey(key))
            {
                safe[key] = value;
            }
        }

        return safe;
    }
}
