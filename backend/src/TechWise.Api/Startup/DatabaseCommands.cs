using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TechWise.Infrastructure.Catalog;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Api.Startup;

/// <summary>
/// Explicit database lifecycle commands.
/// <para>
/// The application never migrates or seeds on normal startup: a running API must not silently
/// mutate a database. An operator or developer runs one of these commands deliberately.
/// </para>
/// <list type="bullet">
/// <item><c>--migrate</c> applies pending EF Core migrations.</item>
/// <item><c>--seed</c> applies migrations, seeds reference data, then imports the reviewed real
/// catalogue bundle from <c>data/catalogue/scan-catalogue.json</c>.</item>
/// <item><c>--import-catalogue</c> imports only the catalogue bundle.</item>
/// </list>
/// The synthetic demo catalogue is no longer seeded into a user-facing database; it survives only
/// as integration-test fixture data.
/// </summary>
public static class DatabaseCommands
{
    public const string Migrate = "--migrate";
    public const string Seed = "--seed";
    public const string ImportCatalogue = "--import-catalogue";

    private const string BundleRelativePath = "data/catalogue/scan-catalogue.json";

    public static bool IsDatabaseCommand(string[] args) =>
        args.Any(argument =>
            string.Equals(argument, Migrate, StringComparison.OrdinalIgnoreCase)
            || string.Equals(argument, Seed, StringComparison.OrdinalIgnoreCase)
            || string.Equals(argument, ImportCatalogue, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Runs a database command when one was requested. Returns <c>true</c> when the process should
    /// exit instead of starting the web host.
    /// </summary>
    public static async Task<bool> TryRunAsync(IServiceProvider services, string[] args, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(args);

        if (!IsDatabaseCommand(args))
        {
            return false;
        }

        await using var scope = services.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<TechWiseDbContext>>();
        await using var context = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToArray();

        if (pending.Length == 0)
        {
            Console.WriteLine("Database schema is already current.");
        }
        else
        {
            await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
            Console.WriteLine($"Applied {pending.Length} migration(s): {string.Join(", ", pending)}");
        }

        var now = DateTimeOffset.UtcNow;

        if (args.Any(argument => string.Equals(argument, Seed, StringComparison.OrdinalIgnoreCase)))
        {
            await ReferenceDataSeeder.SeedAsync(context, now, cancellationToken).ConfigureAwait(false);
            Console.WriteLine("Reference data seeded.");
        }

        if (args.Any(argument => string.Equals(argument, Seed, StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(argument, ImportCatalogue, StringComparison.OrdinalIgnoreCase)))
        {
            var bundlePath = LocateBundle();

            if (bundlePath is null)
            {
                Console.WriteLine(
                    $"Catalogue bundle not found. Expected {BundleRelativePath} next to the backend, " +
                    "or set TECHWISE_CATALOGUE_FILE to its absolute path.");
            }
            else
            {
                var importer = new CatalogueImporter(
                    context,
                    scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger<CatalogueImporter>());
                var result = await importer.ImportAsync(bundlePath, now, cancellationToken).ConfigureAwait(false);
                Console.WriteLine(
                    $"Catalogue imported from {bundlePath}: {result.Created} created, " +
                    $"{result.Updated} updated, {result.Skipped} skipped.");

                foreach (var message in result.Messages.Take(20))
                {
                    Console.WriteLine($"  {message}");
                }
            }
        }

        if (args.Any(argument => string.Equals(argument, Seed, StringComparison.OrdinalIgnoreCase)))
        {
            var demo = await DemoMarketplaceSeeder.SeedAsync(context, now, cancellationToken).ConfigureAwait(false);
            Console.WriteLine(
                $"Demo marketplace data: {demo.Users} user(s), {demo.Assets} asset(s), " +
                $"{demo.Reviews} review(s), {demo.Listings} listing(s). {demo.Message}");

            // The compatibility demo rows depend on the reviewed catalogue products imported above.
            // They are only seeded by the explicit --seed command, never by normal startup.
            var compatibility = await DemoCompatibilitySeeder.SeedAsync(context, now, cancellationToken).ConfigureAwait(false);
            Console.WriteLine(
                $"Demo compatibility data: {compatibility.Rules} rule(s), " +
                $"{compatibility.Relationships} relationship(s), {compatibility.Conditions} condition(s). " +
                compatibility.Message);
        }

        return true;
    }

    /// <summary>
    /// Finds the bundled catalogue without depending on the working directory. The environment
    /// variable wins so a deployment can point at a reviewed bundle outside the source tree.
    /// </summary>
    private static string? LocateBundle()
    {
        var configured = Environment.GetEnvironmentVariable("TECHWISE_CATALOGUE_FILE");

        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return Path.GetFullPath(configured);
        }

        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, BundleRelativePath)
        };

        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());

        for (var depth = 0; depth < 6 && directory is not null; depth++, directory = directory.Parent)
        {
            candidates.Add(Path.Combine(directory.FullName, BundleRelativePath));
            candidates.Add(Path.Combine(directory.FullName, "backend", BundleRelativePath));
        }

        return candidates.FirstOrDefault(File.Exists);
    }
}
