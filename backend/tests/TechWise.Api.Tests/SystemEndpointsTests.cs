using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TechWise.Api.Tests;

public sealed class SystemEndpointsTests(TechWiseApiFactory factory)
    : IClassFixture<TechWiseApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsOk_WithDiagnosticChecks()
    {
        var response = await _client.GetAsync("/api/v1/system/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal("ok", root.GetProperty("status").GetString());
        Assert.Equal("TechWise.Api", root.GetProperty("service").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("version").GetString()));
        Assert.True(root.GetProperty("uptimeSeconds").GetDouble() >= 0);

        var checks = root.GetProperty("checks").EnumerateArray()
            .ToDictionary(
                check => check.GetProperty("name").GetString()!,
                check => check.GetProperty("status").GetString());

        Assert.Equal("ok", checks["api"]);
        Assert.Equal("not_configured", checks["persistence"]);
        Assert.Equal("ok", checks["identity"]);
        Assert.Equal("not_configured", checks["ai"]);
    }

    [Fact]
    public async Task Readiness_Returns503_WhenTheDatabaseIsNotConfigured()
    {
        var response = await _client.GetAsync("/api/v1/system/readiness");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("not_ready", document.RootElement.GetProperty("status").GetString());

        var checks = document.RootElement.GetProperty("checks").EnumerateArray()
            .ToDictionary(
                check => check.GetProperty("name").GetString()!,
                check => check.GetProperty("status").GetString());

        Assert.Equal("ok", checks["api"]);
        Assert.Equal("not_configured", checks["persistence"]);
        // JWT bearer authentication is registered, so identity itself is configured; readiness is
        // still correctly not_ready because persistence is not.
        Assert.Equal("ok", checks["identity"]);
    }

    [Fact]
    public async Task Readiness_DoesNotExposeConfigurationSecrets()
    {
        var response = await _client.GetAsync("/api/v1/system/readiness");
        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("connectionString", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Persistence:", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnknownRoute_ReturnsProblemJson404()
    {
        var response = await _client.GetAsync("/api/v1/system/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal(404, root.GetProperty("status").GetInt32());
        Assert.Equal("not_found", root.GetProperty("code").GetString());
        Assert.Equal("/api/v1/system/does-not-exist", root.GetProperty("instance").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Cors_Preflight_AllowsConfiguredOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/system/health");
        request.Headers.Add("Origin", TechWiseApiFactory.AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "x-correlation-id");

        var response = await _client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Equal(TechWiseApiFactory.AllowedOrigin, values!.Single());
    }

    [Fact]
    public async Task Cors_Preflight_RejectsUnknownOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/system/health");
        request.Headers.Add("Origin", "http://unknown.example");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await _client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task CorrelationId_IsEchoed_WhenSafe()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/health");
        request.Headers.Add("X-Correlation-Id", "phase2-verification-001");

        var response = await _client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("X-Correlation-Id", out var values));
        Assert.Equal("phase2-verification-001", values!.Single());
    }

    [Fact]
    public async Task CorrelationId_IsReplaced_WhenUnsafe()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/health");
        request.Headers.TryAddWithoutValidation("X-Correlation-Id", "bad value with spaces");

        var response = await _client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("X-Correlation-Id", out var values));
        var value = values!.Single();
        Assert.NotEqual("bad value with spaces", value);
        Assert.Matches("^[A-Za-z0-9._-]{1,128}$", value);
    }

    [Fact]
    public async Task UnhandledException_ReturnsProblemJson500()
    {
        var response = await _client.GetAsync("/api/v1/__test/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("internal_error", document.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Root_ReturnsServiceDescriptor()
    {
        var response = await _client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("TechWise.Api", payload.GetProperty("service").GetString());
        Assert.Equal("Database and Persistence", payload.GetProperty("phase").GetString());
        Assert.Equal("/api/v1/system/health", payload.GetProperty("health").GetString());
    }
}
