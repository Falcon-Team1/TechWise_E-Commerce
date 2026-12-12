using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace TechWise.Api.Tests;

/// <summary>
/// Covers the endpoints the delivery audit reported as untested: lifecycle advice, the seller's own
/// listings, and blocking-condition resolution. The assertions stay on the security boundary, which
/// is the part every caller depends on, and on the empty-state contract for a fresh account.
/// </summary>
[Collection("sqlserver")]
public sealed class AuditEndpointAuthorizationTests(SqlServerFixture fixture)
{
    [Fact]
    public async Task Lifecycle_advice_requires_authentication()
    {
        var anonymous = await fixture.Client.PostAsJsonAsync("/api/v1/lifecycle/advise", new
        {
            productAssetId = Guid.NewGuid(),
            horizonMonths = 12
        });

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (token, _) = await fixture.RegisterAsync($"audit.lifecycle.{Guid.NewGuid():N}@techwise.test");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/lifecycle/advise")
        {
            Content = JsonContent.Create(new
            {
                productAssetId = Guid.NewGuid(),
                horizonMonths = 12
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // A signed-in caller still cannot ask for advice about an asset they do not own.
        var owned = await fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, owned.StatusCode);
    }

    [Fact]
    public async Task My_listings_requires_authentication_and_starts_empty()
    {
        var anonymous = await fixture.Client.GetAsync("/api/v1/marketplace/my-listings");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (token, _) = await fixture.RegisterAsync($"audit.listings.{Guid.NewGuid():N}@techwise.test");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/marketplace/my-listings");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", (await response.Content.ReadAsStringAsync()).Trim());
    }

    [Fact]
    public async Task Resolving_a_blocking_condition_requires_a_reviewer()
    {
        var anonymous = await fixture.Client.PostAsync(
            $"/api/v1/marketplace/blocking-conditions/{Guid.NewGuid()}/resolve",
            content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (token, _) = await fixture.RegisterAsync($"audit.block.{Guid.NewGuid():N}@techwise.test");
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/marketplace/blocking-conditions/{Guid.NewGuid()}/resolve");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
