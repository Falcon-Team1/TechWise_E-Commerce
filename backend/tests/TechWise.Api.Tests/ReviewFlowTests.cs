using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace TechWise.Api.Tests;

/// <summary>
/// Reviews belong to a persisted product asset and user. This test proves the whole contract:
/// only an owner can create one, the row survives the request, and a different account reads the
/// same review back from the database-backed catalogue endpoint.
/// </summary>
[Collection("sqlserver")]
public sealed class ReviewFlowTests(SqlServerFixture fixture)
{
    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string? token,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, path);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await fixture.Client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private async Task<(Guid AssetId, Guid ProductId)> OwnedAssetAsync(string token)
    {
        var assetId = await fixture.RegisterAssetAsync(token);
        var assets = await ReadAsync(await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", token));

        var productId = assets.EnumerateArray()
            .Single(asset => asset.GetProperty("productAssetId").GetString() == assetId.ToString())
            .GetProperty("productId").GetString();

        return (assetId, Guid.Parse(productId!));
    }

    [Fact]
    public async Task Owner_review_is_persisted_and_visible_to_another_user()
    {
        var (authorToken, authorId) = await fixture.RegisterAsync($"review.author.{Guid.NewGuid():N}@techwise.test");
        var (assetId, productId) = await OwnedAssetAsync(authorToken);

        var body =
            "The device arrived in the condition described and has been reliable for daily work. " +
            "This text is long enough to satisfy the recorded review rule.";

        var create = await SendAsync(HttpMethod.Post, "/api/v1/reviews", authorToken, new
        {
            productAssetId = assetId,
            rating = 4,
            title = "Reliable after three months",
            body
        });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await ReadAsync(create);
        Assert.True(created.GetProperty("isVerifiedOwnership").GetBoolean());
        Assert.Equal(4, created.GetProperty("rating").GetInt32());

        // A second account reads exactly the same persisted review from the public catalogue route.
        var (otherToken, _) = await fixture.RegisterAsync($"review.other.{Guid.NewGuid():N}@techwise.test");
        var asOther = await SendAsync(
            HttpMethod.Get,
            $"/api/v1/catalog/products/{productId}/reviews",
            otherToken);

        Assert.Equal(HttpStatusCode.OK, asOther.StatusCode);
        var reviews = await ReadAsync(asOther);
        var stored = reviews.EnumerateArray()
            .Single(review => review.GetProperty("reviewId").GetString() == created.GetProperty("reviewId").GetString());

        Assert.Equal(4, stored.GetProperty("rating").GetInt32());
        Assert.Equal(body, stored.GetProperty("body").GetString());
        Assert.False(string.IsNullOrWhiteSpace(stored.GetProperty("authorDisplayName").GetString()));

        // A second review for the same asset/author is refused by the unique ownership rule.
        var duplicate = await SendAsync(HttpMethod.Post, "/api/v1/reviews", authorToken, new
        {
            productAssetId = assetId,
            rating = 5,
            title = "Duplicate",
            body
        });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        // The row is in the Reviews table, not a frontend array or local storage.
        await using var context = await fixture.CreateContextAsync();
        var persisted = await context.Reviews
            .AsNoTracking()
            .SingleAsync(review => review.ReviewId == Guid.Parse(created.GetProperty("reviewId").GetString()!));

        Assert.Equal(authorId, persisted.AuthorUserId);
        Assert.Equal(assetId, persisted.ProductAssetId);
        Assert.True(persisted.IsVerifiedOwnership);
    }

    [Fact]
    public async Task Review_for_an_asset_the_user_does_not_own_is_rejected()
    {
        var (ownerToken, _) = await fixture.RegisterAsync($"review.owner.{Guid.NewGuid():N}@techwise.test");
        var (assetId, _) = await OwnedAssetAsync(ownerToken);

        var (intruderToken, _) = await fixture.RegisterAsync($"review.intruder.{Guid.NewGuid():N}@techwise.test");

        var response = await SendAsync(HttpMethod.Post, "/api/v1/reviews", intruderToken, new
        {
            productAssetId = assetId,
            rating = 5,
            title = "Not mine",
            body = "This review should never be accepted because the asset belongs to another account."
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
