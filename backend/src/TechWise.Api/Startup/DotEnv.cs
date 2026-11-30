namespace TechWise.Api.Startup;

/// <summary>
/// Loads a local, git-ignored <c>.env</c> file into process environment variables.
/// <para>
/// Environment configuration is the supported way to supply secrets (AI_API_KEY, JWT signing key,
/// production connection strings). A developer convenience file is read only when it exists, never
/// overrides a variable that is already set, and never logs a value. Parsing is deliberately small:
/// <c>KEY=VALUE</c>, optional surrounding quotes, <c>#</c> comments.
/// </para>
/// </summary>
public static class DotEnv
{
    /// <summary>
    /// Walks up from <paramref name="startDirectory"/> looking for a <c>.env</c> file, so running the
    /// API from its project directory still finds <c>backend/.env</c>.
    /// </summary>
    public static void LoadNearest(string startDirectory, int maxLevels = 4)
    {
        try
        {
            var directory = new DirectoryInfo(startDirectory);

            for (var level = 0; level <= maxLevels && directory is not null; level++)
            {
                var candidate = Path.Combine(directory.FullName, ".env");

                if (File.Exists(candidate))
                {
                    Load(candidate);
                    return;
                }

                directory = directory.Parent;
            }
        }
        catch (IOException)
        {
            // A missing or unreadable convenience file must never stop the API from starting.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static void Load(string path)
    {
        foreach (var rawLine in File.ReadAllLines(path))
        {
            var line = rawLine.Trim();

            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line["export ".Length..].TrimStart();
            }

            var separator = line.IndexOf('=');

            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();

            if (value.Length >= 2
                && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
            {
                value = value[1..^1];
            }

            if (key.Length > 0 && Environment.GetEnvironmentVariable(key) is null)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
