using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TechWise.Api.Tests;

public sealed class ValidationEndpointTests(TechWiseApiFactory factory)
    : IClassFixture<TechWiseApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task InvalidRequest_Returns400ValidationProblem()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/__test/validate",
            new { name = "", quantity = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal(400, root.GetProperty("status").GetInt32());
        Assert.Equal("validation_failed", root.GetProperty("code").GetString());
        Assert.Equal("urn:techwise:problem:validation_failed", root.GetProperty("type").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));

        var errors = root.GetProperty("errors");
        Assert.Equal("Name is required.", errors.GetProperty("Name")[0].GetString());
        Assert.Equal("Quantity must be greater than zero.", errors.GetProperty("Quantity")[0].GetString());
    }

    [Fact]
    public async Task ValidRequest_IsAccepted()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/__test/validate",
            new { name = "TechWise", quantity = 3 });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task BusinessRuleViolation_Returns422Problem()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/__test/business-rule",
            new { name = "TechWise", quantity = 11 });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal(422, root.GetProperty("status").GetInt32());
        Assert.Equal("business_rule_violated", root.GetProperty("code").GetString());
        Assert.Equal(
            "Quantity exceeds the allowed limit.",
            root.GetProperty("errors").GetProperty("probe.quantity_limit")[0].GetString());
    }
}

public sealed class AccessBoundaryEndpointTests(TechWiseApiFactory factory)
    : IClassFixture<TechWiseApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task ProtectedOperation_WithoutIdentity_Returns401Problem()
    {
        var response = await _client.GetAsync("/api/v1/__test/protected/customer");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("unauthorized", document.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task PublicOperation_RemainsOpen()
    {
        var response = await _client.GetAsync("/api/v1/__test/public");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

public sealed class AuthorizedAccessBoundaryEndpointTests(AuthorizedTechWiseApiFactory factory)
    : IClassFixture<AuthorizedTechWiseApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task MatchingRole_IsAllowed()
    {
        var response = await _client.SendAsync(RequestAs("user-1", "Customer", "/api/v1/__test/protected/customer"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MissingRole_Returns403Problem()
    {
        var response = await _client.SendAsync(RequestAs("user-1", "Customer", "/api/v1/__test/protected/admin"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("forbidden", document.RootElement.GetProperty("code").GetString());
    }

    private static HttpRequestMessage RequestAs(string userId, string roles, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-Test-User-Id", userId);
        request.Headers.Add("X-Test-Roles", roles);
        return request;
    }
}
