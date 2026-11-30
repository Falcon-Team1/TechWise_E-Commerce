using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Design-time context factory used by <c>dotnet ef</c>.
/// <para>
/// It reads the same <c>Persistence</c> section as the API host, so a generated migration always
/// targets the configured provider. It falls back to the development LocalDB database so
/// migration generation works on a clean machine; that fallback is never used at runtime.
/// </para>
/// </summary>
public sealed class TechWiseDbContextDesignTimeFactory : IDesignTimeDbContextFactory<TechWiseDbContext>
{
    private const string DesignTimeConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=TechWise;Trusted_Connection=True;TrustServerCertificate=True";

    public TechWiseDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration["Persistence:ConnectionString"];

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = DesignTimeConnectionString;
        }

        var options = new DbContextOptionsBuilder<TechWiseDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(TechWiseDbContext).Assembly.FullName))
            .Options;

        return new TechWiseDbContext(options);
    }
}
