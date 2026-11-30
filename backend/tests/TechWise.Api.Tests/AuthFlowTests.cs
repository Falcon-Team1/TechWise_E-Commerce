using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TechWise.Api.Tests;

/// <summary>
/// Real HTTP authentication flow against SQL Server: registration, credential verification, token
/// issuance, and the requirement that protected endpoints reject anonymous callers themselves.
/// </summary>
[Collection("sqlserver")]
public sealed class AuthFlowTests(SqlServerFixture fixture)
{
    [Fact]
    public async Task Register_creates_a_customer_account_and_returns_a_token()
    {
        var email = $"register.{Guid.NewGuid():N}@techwise.test";
        var response = await fixture.Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            displayName = "Amina",
            password = "TechWise123!"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("accessToken").GetString()));
        Assert.Equal(email, root.GetProperty("user").GetProperty("email").GetString());

        var roles = root.GetProperty("user").GetProperty("roles").EnumerateArray().Select(item => item.GetString()).ToList();
        Assert.Contains("Customer", roles);
        Assert.DoesNotContain("Reviewer", roles);
        Assert.DoesNotContain("Administrator", roles);
    }

    [Fact]
    public async Task Register_rejects_a_duplicate_email_with_conflict()
    {
        var email = $"duplicate.{Guid.NewGuid():N}@techwise.test";
        await fixture.RegisterAsync(email);

        var response = await fixture.Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            displayName = "Duplicate",
            password = "TechWise123!"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SignIn_rejects_a_wrong_password_with_unauthorized()
    {
        var email = $"wrongpass.{Guid.NewGuid():N}@techwise.test";
        await fixture.RegisterAsync(email);

        var response = await fixture.Client.PostAsJsonAsync("/api/v1/auth/sign-in", new
        {
            email,
            password = "NotThePassword1!"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_requires_a_bearer_token()
    {
        var anonymous = await fixture.Client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var email = $"me.{Guid.NewGuid():N}@techwise.test";
        var (token, userId) = await fixture.RegisterAsync(email);

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var authorised = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, authorised.StatusCode);

        using var document = JsonDocument.Parse(await authorised.Content.ReadAsStringAsync());
        Assert.Equal(userId, Guid.Parse(document.RootElement.GetProperty("userId").GetString()!));
    }

    [Fact]
    public async Task Bearer_token_with_a_tampered_signature_is_rejected()
    {
        var email = $"tamper.{Guid.NewGuid():N}@techwise.test";
        var (token, _) = await fixture.RegisterAsync(email);
        var tampered = token[..^4] + "AAAA";

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tampered);

        var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Ownership_endpoints_reject_anonymous_callers()
    {
        var response = await fixture.Client.GetAsync("/api/v1/ownership/assets");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
