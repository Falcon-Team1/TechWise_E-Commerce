using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using TechWise.Api.ErrorHandling;

namespace TechWise.Api.Tests;

/// <summary>
/// Phase 8: administration and boundary hardening. These tests use the real HTTP pipeline, so the
/// security headers and CORS decisions are the ones a browser would actually receive. The
/// production-error test drives the exception handler directly because the test host runs in
/// Development.
/// </summary>
[Collection("sqlserver")]
public sealed class Phase8AdminSecurityTests(SqlServerFixture fixture)
{
    private const string AllowedOrigin = "http://localhost:5173";
    private const string Password = "TechWise123!";

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private async Task<(string Token, Guid UserId, string Email)> AdministratorAsync()
    {
        var email = $"phase8.admin.{Guid.NewGuid():N}@techwise.test";
        var (_, userId) = await fixture.RegisterAsync(email);
        await fixture.GrantRoleAsync(userId, "Administrator");

        return (await fixture.SignInAsync(email), userId, email);
    }

    private async Task<IReadOnlyList<string>> ProductIdsAsync(int count, string category)
    {
        using var document = JsonDocument.Parse(
            await fixture.Client.GetStringAsync($"/api/v1/catalog/products?page=1&pageSize={count}&category={category}"));

        return document.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("product").GetProperty("productId").GetString()!)
            .ToList();
    }

    [Fact]
    public async Task Role_changes_are_audited_and_the_trail_is_administrator_only()
    {
        var (adminToken, _, _) = await AdministratorAsync();
        var (customerToken, customerId) = await fixture.RegisterAsync($"phase8.target.{Guid.NewGuid():N}@techwise.test");
        using var grantRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/admin/users/{customerId}/roles")
        {
            Content = JsonContent.Create(new { roleCode = "Reviewer" })
        };
        grantRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var grant = await fixture.Client.SendAsync(grantRequest);
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);

        using var trailRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/audit/role-changes");
        trailRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var trail = await fixture.Client.SendAsync(trailRequest);
        Assert.Equal(HttpStatusCode.OK, trail.StatusCode);

        var entries = (await ReadAsync(trail)).EnumerateArray().ToList();
        Assert.Contains(entries, entry =>
            entry.GetProperty("action").GetString() == "admin.role.grant"
            && entry.GetProperty("targetId").GetString() == customerId.ToString()
            && (entry.GetProperty("metadataJson").GetString() ?? string.Empty).Contains("Reviewer", StringComparison.Ordinal));

        // The trail is not visible to an ordinary customer.
        using var forbiddenRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/audit/role-changes");
        forbiddenRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);

        var forbidden = await fixture.Client.SendAsync(forbiddenRequest);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task The_last_administrator_cannot_be_revoked()
    {
        var (adminToken, adminId, adminEmail) = await AdministratorAsync();

        using var revoke = new HttpRequestMessage(
            HttpMethod.Delete,
            $"/api/v1/admin/users/{adminId}/roles/Administrator");
        revoke.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var response = await fixture.Client.SendAsync(revoke);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("last_administrator", (await ReadAsync(response)).GetProperty("code").GetString());

        // The account still holds the role: the refusal is not a partial write.
        using var lookup = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/admin/users?email={Uri.EscapeDataString(adminEmail)}");
        lookup.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var current = await fixture.Client.SendAsync(lookup);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        Assert.Contains(
            (await ReadAsync(current))[0].GetProperty("roles").EnumerateArray().Select(role => role.GetString()),
            role => role == "Administrator");
    }

    [Fact]
    public async Task Security_headers_are_present_on_success_and_error_responses()
    {
        var success = await fixture.Client.GetAsync("/api/v1/catalog/categories");
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);

        var notFound = await fixture.Client.GetAsync($"/api/v1/definitely-missing/{Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);

        foreach (var response in new[] { success, notFound })
        {
            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
            Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
            Assert.Contains("camera=()", response.Headers.GetValues("Permissions-Policy").Single(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Cors_allows_the_configured_origin_and_rejects_unknown_origins()
    {
        using var allowed = new HttpRequestMessage(HttpMethod.Get, "/api/v1/catalog/categories");
        allowed.Headers.Add("Origin", AllowedOrigin);

        var allowedResponse = await fixture.Client.SendAsync(allowed);
        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
        Assert.Equal(AllowedOrigin, allowedResponse.Headers.GetValues("Access-Control-Allow-Origin").Single());

        using var unknown = new HttpRequestMessage(HttpMethod.Get, "/api/v1/catalog/categories");
        unknown.Headers.Add("Origin", "https://evil.example");

        var unknownResponse = await fixture.Client.SendAsync(unknown);
        Assert.Equal(HttpStatusCode.OK, unknownResponse.StatusCode);
        Assert.False(unknownResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Over_posted_identity_fields_cannot_escalate_a_registration()
    {
        var suppliedUserId = Guid.NewGuid();
        var email = $"phase8.overpost.{Guid.NewGuid():N}@techwise.test";

        var response = await fixture.Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            displayName = "Over Post",
            password = Password,
            role = "Administrator",
            roles = new[] { "Administrator" },
            userId = suppliedUserId,
            accountStatusCode = "Suspended"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReadAsync(response);
        var returnedId = Guid.Parse(body.GetProperty("user").GetProperty("userId").GetString()!);
        var roles = body.GetProperty("user").GetProperty("roles").EnumerateArray().Select(role => role.GetString()).ToList();

        Assert.NotEqual(suppliedUserId, returnedId);
        Assert.Equal(new[] { "Customer" }, roles);

        // The authoritative check is the server-side principal, not the response echo.
        using var me = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        me.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            body.GetProperty("accessToken").GetString());

        var principal = await ReadAsync(await fixture.Client.SendAsync(me));
        Assert.Equal(
            new[] { "Customer" },
            principal.GetProperty("roles").EnumerateArray().Select(role => role.GetString()).ToList());
    }

    [Fact]
    public async Task Over_posted_price_is_ignored_and_the_catalogue_price_is_charged()
    {
        var (token, _) = await fixture.RegisterAsync($"phase8.price.{Guid.NewGuid():N}@techwise.test");
        var productId = (await ProductIdsAsync(1, "laptops")).Single();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/commerce/cart/items")
        {
            Content = JsonContent.Create(new
            {
                productId,
                quantity = 1,
                unitPrice = 0.01m,
                price = 0.01m,
                totalAmount = 0.01m
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cart = await ReadAsync(response);
        var item = cart.GetProperty("items")[0];
        var unitPrice = item.GetProperty("unitPrice").GetDecimal();

        Assert.True(unitPrice > 0.01m, "The client-supplied unit price must not be accepted.");
        Assert.Equal(unitPrice, cart.GetProperty("totalAmount").GetDecimal());
    }

    [Fact]
    public async Task Production_error_responses_do_not_leak_exception_details()
    {
        var handler = new GlobalExceptionHandler(
            NullLogger<GlobalExceptionHandler>.Instance,
            new StubHostEnvironment("Production"));

        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v1/secret-path";
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException("Server=prod;Password=hunter2; at C:\\deploy\\app"),
            CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();

        Assert.Contains("internal_error", body, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("C:\\deploy", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "TechWise.Api.Tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
