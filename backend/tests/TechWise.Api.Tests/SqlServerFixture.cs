using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TechWise.Domain.Access;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Api.Tests;

/// <summary>
/// Hosts the real API against a unique SQL Server LocalDB database. Each fixture migrates the real
/// EF Core migration and seeds the reference and demonstration data, so the tests exercise the same
/// schema and services used at runtime instead of an in-memory substitute.
/// </summary>
public sealed class SqlServerApiFactory(string databaseName) : TechWiseApiFactory
{
    public string DatabaseName { get; } = databaseName;

    public static string ConnectionStringFor(string name) =>
        $"Server=(localdb)\\MSSQLLocalDB;Database={name};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Persistence:Provider", "sqlserver");
        builder.UseSetting("Persistence:ConnectionString", ConnectionStringFor(DatabaseName));

        // The suite registers many accounts in one process; the production default stays restrictive.
        builder.UseSetting("RateLimiting:Authentication:PermitLimit", "10000");

        // Evidence storage is redirected to a temporary root with a small limit so validation can be
        // exercised without writing multi-megabyte payloads.
        builder.UseSetting("Evidence:StorageRoot", Path.Combine(Path.GetTempPath(), "techwise-evidence-tests", DatabaseName));
        builder.UseSetting("Evidence:MaxBytes", "2048");

        // Tests exercise the mock provider's explicit success/failure/cancel simulation.
        builder.UseSetting("Payment:Mock:AllowOutcomeOverride", "true");

        // Command logging stays on so an integration failure can be traced to the exact SQL.
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "Information");

        // Password recovery writes to a per-database outbox the test can read. No provider is needed.
        builder.UseSetting("Email:Provider", "console");
        builder.UseSetting(
            "Email:DevOutboxPath",
            Path.Combine(Path.GetTempPath(), "techwise-email-tests", DatabaseName));

        // The frontend dev origin is the only browser origin the CORS policy may allow.
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:5173");
    }
}

public sealed class SqlServerFixture : IAsyncLifetime
{
    public string DatabaseName { get; } = $"TechWise_Tests_{Guid.NewGuid():N}";

    public SqlServerApiFactory Factory { get; private set; } = null!;

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Factory = new SqlServerApiFactory(DatabaseName);
        Client = Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        await db.Database.MigrateAsync();

        var now = DateTimeOffset.UtcNow;
        await ReferenceDataSeeder.SeedAsync(db, now);
        await DemoCatalogueSeeder.SeedAsync(db, now);
    }

    public async Task DisposeAsync()
    {
        try
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
            await db.Database.EnsureDeletedAsync();
        }
        catch (InvalidOperationException)
        {
            // The database may already be gone if a migration test removed it.
        }

        Client.Dispose();
        Factory.Dispose();
    }

    public async Task<(string AccessToken, Guid UserId)> RegisterAsync(string email, string password = "TechWise123!")
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            displayName = "Test User",
            password
        });

        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = document.RootElement.GetProperty("accessToken").GetString();
        var userId = document.RootElement.GetProperty("user").GetProperty("userId").GetString();

        Assert.False(string.IsNullOrWhiteSpace(token));
        return (token!, Guid.Parse(userId!));
    }

    public async Task<string> SignInAsync(string email, string password = "TechWise123!")
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/sign-in", new { email, password });
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("accessToken").GetString()!;
    }

    /// <summary>
    /// Grants a role directly in the database so reviewer-only operations can be exercised. The API
    /// intentionally has no self-service role escalation endpoint.
    /// </summary>
    public async Task GrantRoleAsync(Guid userId, string roleCode, DateTimeOffset? now = null)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var role = await db.Roles.SingleAsync(item => item.RoleCode == roleCode);

        db.UserRoleAssignments.Add(new UserRoleAssignment
        {
            UserId = userId,
            RoleId = role.RoleId,
            AssignedAt = now ?? DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync();
    }

    public static HttpClient Authorized(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task<Guid> RegisterAssetAsync(string token)
    {
        using var catalogue = JsonDocument.Parse(
            await Client.GetStringAsync("/api/v1/catalog/products?category=laptops&page=1&pageSize=5"));

        var productId = catalogue.RootElement.GetProperty("items")[0].GetProperty("product").GetProperty("productId").GetString();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/ownership/assets")
        {
            Content = JsonContent.Create(new { productId })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await Client.SendAsync(request);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return Guid.Parse(document.RootElement.GetProperty("productAssetId").GetString()!);
    }

    private readonly List<AsyncServiceScope> contexts = [];

    public Task<TechWiseDbContext> CreateContextAsync()
    {
        // The scope is retained so the returned context stays usable for the test's lifetime.
        var scope = Factory.Services.CreateAsyncScope();
        contexts.Add(scope);

        return Task.FromResult(scope.ServiceProvider.GetRequiredService<TechWiseDbContext>());
    }

    public static string RoleReviewer => AccessRole.Reviewer;
}

[CollectionDefinition("sqlserver")]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>;
