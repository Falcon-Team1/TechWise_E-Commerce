using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace TechWise.Api.Tests;

/// <summary>
/// Checkout and resale meet at the acquisition channel. These tests exercise the real HTTP path:
/// a mock payment creates ownership, and the asset bought through TechWise must be able to reach a
/// deterministic Eligible resale assessment. They would have caught the channel mismatch between
/// commerce and marketplace eligibility.
/// </summary>
[Collection("sqlserver")]
public sealed class CheckoutResaleTests(SqlServerFixture fixture)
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

    private async Task<string> FirstProductIdAsync()
    {
        using var catalogue = JsonDocument.Parse(
            await fixture.Client.GetStringAsync("/api/v1/catalog/products?category=laptops&page=1&pageSize=1"));

        return catalogue.RootElement.GetProperty("items")[0]
            .GetProperty("product").GetProperty("productId").GetString()!;
    }

    private async Task<(string Token, string ProductId)> BuyAsync(string outcome)
    {
        var (token, _) = await fixture.RegisterAsync($"buyer.{Guid.NewGuid():N}@techwise.test");
        var productId = await FirstProductIdAsync();

        var add = await SendAsync(HttpMethod.Post, "/api/v1/commerce/cart/items", token, new
        {
            productId = Guid.Parse(productId),
            quantity = 1
        });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);

        var checkout = await SendAsync(HttpMethod.Post, "/api/v1/commerce/checkout", token, new
        {
            idempotencyKey = $"checkout-{Guid.NewGuid():N}",
            paymentMethodCode = "Online",
            deliveryAddress = "12 Audit Street, Cairo, Egypt",
            simulatedOutcome = outcome
        });
        Assert.Equal(HttpStatusCode.OK, checkout.StatusCode);

        var checkoutBody = await ReadAsync(checkout);

        if (outcome == "success")
        {
            Assert.True(checkoutBody.GetProperty("ownershipCreated").GetBoolean());
            Assert.Equal("Paid", checkoutBody.GetProperty("order").GetProperty("statusCode").GetString());
        }
        else
        {
            Assert.False(checkoutBody.GetProperty("ownershipCreated").GetBoolean());
        }

        return (token, productId);
    }

    [Fact]
    public async Task Successful_checkout_creates_ownership()
    {
        var (token, productId) = await BuyAsync("success");

        var assets = await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", token);
        Assert.Equal(HttpStatusCode.OK, assets.StatusCode);
        var body = await ReadAsync(assets);

        Assert.Contains(
            body.EnumerateArray(),
            asset => asset.GetProperty("productId").GetString() == productId);
    }

    /// <summary>
    /// Satisfies the electronics category policy introduced in Phase 9: item and serial
    /// photographs must be accepted, and a platform condition assessment must exist.
    /// </summary>
    private async Task SubmitElectronicsEvidenceAsync(string listingId, string sellerToken, string reviewerToken)
    {
        foreach (var evidenceType in new[] { "ItemPhoto", "SerialPhoto" })
        {
            var evidence = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence", sellerToken, new
            {
                evidenceTypeCode = evidenceType,
                fileName = $"{evidenceType}.jpg",
                contentType = "image/jpeg",
                sizeBytes = 2048,
                storageReference = $"test://{evidenceType}.jpg"
            });
            Assert.Equal(HttpStatusCode.Created, evidence.StatusCode);
            var evidenceId = (await ReadAsync(evidence)).GetProperty("evidenceSubmissionId").GetString()!;

            var assessment = await SendAsync(
                HttpMethod.Post,
                $"/api/v1/marketplace/listings/{listingId}/evidence/{evidenceId}/assessment",
                reviewerToken,
                new { outcomeCode = "Accepted", detail = "Evidence matches the platform checkout." });
            Assert.Equal(HttpStatusCode.OK, assessment.StatusCode);
        }

        var condition = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/condition",
            reviewerToken,
            new { gradeCode = "Good", detail = "Physical condition reviewed against the submitted photographs." });
        Assert.Equal(HttpStatusCode.OK, condition.StatusCode);
    }

    [Fact]
    public async Task Failed_checkout_creates_no_ownership()
    {
        var (token, _) = await BuyAsync("failed");

        var assets = await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", token);
        Assert.Equal(HttpStatusCode.OK, assets.StatusCode);
        Assert.Empty((await ReadAsync(assets)).EnumerateArray());
    }

    [Fact]
    public async Task Platform_purchase_reaches_eligible_resale_assessment()
    {
        var (sellerToken, productId) = await BuyAsync("success");

        var assets = await ReadAsync(await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", sellerToken));
        var assetId = assets.EnumerateArray()
            .First(asset => asset.GetProperty("productId").GetString() == productId)
            .GetProperty("productAssetId").GetString()!;

        var create = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", sellerToken, new
        {
            productAssetId = Guid.Parse(assetId),
            title = "Checkout-to-resale regression",
            askingPrice = 12000m
        });
        Assert.True(
            create.StatusCode == HttpStatusCode.Created,
            $"create failed: {create.StatusCode} {await create.Content.ReadAsStringAsync()}");
        var listingId = (await ReadAsync(create)).GetProperty("resaleListingId").GetString()!;

        var submit = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/submit", sellerToken);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);

        var reviewerEmail = $"checkout.reviewer.{Guid.NewGuid():N}@techwise.test";
        var (_, reviewerId) = await fixture.RegisterAsync(reviewerEmail);
        await fixture.GrantRoleAsync(reviewerId, SqlServerFixture.RoleReviewer);
        var reviewerToken = await fixture.SignInAsync(reviewerEmail);

        await SubmitElectronicsEvidenceAsync(listingId, sellerToken, reviewerToken);

        var eligibility = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/eligibility", reviewerToken);
        Assert.Equal(HttpStatusCode.OK, eligibility.StatusCode);

        var eligibilityBody = await ReadAsync(eligibility);
        Assert.True(
            eligibilityBody.GetProperty("outcome").GetString() == "Eligible",
            eligibilityBody.ToString());
    }

    /// <summary>
    /// Builds a genuinely Live listing: platform purchase, draft, submit, accepted evidence,
    /// reviewer eligibility, publish. Used by the exploit regression test.
    /// </summary>
    private async Task<(string SellerToken, string ListingId, Guid AssetId)> PublishPlatformListingAsync()
    {
        var (sellerToken, productId) = await BuyAsync("success");

        var assets = await ReadAsync(await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", sellerToken));
        var assetId = Guid.Parse(assets.EnumerateArray()
            .First(asset => asset.GetProperty("productId").GetString() == productId)
            .GetProperty("productAssetId").GetString()!);

        var create = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", sellerToken, new
        {
            productAssetId = assetId,
            title = "Live listing for exploit regression",
            askingPrice = 12000m
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var listingId = (await ReadAsync(create)).GetProperty("resaleListingId").GetString()!;

        Assert.Equal(
            HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/submit", sellerToken)).StatusCode);

        var reviewerEmail = $"exploit.reviewer.{Guid.NewGuid():N}@techwise.test";
        var (_, reviewerId) = await fixture.RegisterAsync(reviewerEmail);
        await fixture.GrantRoleAsync(reviewerId, SqlServerFixture.RoleReviewer);
        var reviewerToken = await fixture.SignInAsync(reviewerEmail);

        await SubmitElectronicsEvidenceAsync(listingId, sellerToken, reviewerToken);

        Assert.Equal(
            HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/eligibility", reviewerToken)).StatusCode);

        var publish = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/publish", sellerToken);
        Assert.True(
            publish.StatusCode == HttpStatusCode.OK,
            $"publish failed: {publish.StatusCode} {await publish.Content.ReadAsStringAsync()}");
        Assert.Equal("Active", (await ReadAsync(publish)).GetProperty("statusCode").GetString());

        return (sellerToken, listingId, assetId);
    }

    [Fact]
    public async Task Cart_checkout_cannot_inject_a_resale_listing_and_steal_ownership()
    {
        var (sellerToken, listingId, assetId) = await PublishPlatformListingAsync();

        var (attackerToken, _) = await fixture.RegisterAsync($"attacker.{Guid.NewGuid():N}@techwise.test");
        var cartProductId = await FirstProductIdAsync();

        var add = await SendAsync(HttpMethod.Post, "/api/v1/commerce/cart/items", attackerToken, new
        {
            productId = Guid.Parse(cartProductId),
            quantity = 1
        });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);

        // The exploit: an ordinary cart checkout that names the seller's unrelated listing.
        var checkout = await SendAsync(HttpMethod.Post, "/api/v1/commerce/checkout", attackerToken, new
        {
            idempotencyKey = $"exploit-{Guid.NewGuid():N}",
            paymentMethodCode = "Online",
            deliveryAddress = "1 Exploit Lane, Cairo, Egypt",
            simulatedOutcome = "success",
            resaleListingId = Guid.Parse(listingId)
        });

        Assert.True(
            checkout.StatusCode == HttpStatusCode.OK,
            $"checkout rejected unexpectedly: {checkout.StatusCode} {await checkout.Content.ReadAsStringAsync()}");

        var checkoutBody = await ReadAsync(checkout);
        var orderId = Guid.Parse(checkoutBody.GetProperty("order").GetProperty("orderId").GetString()!);

        // The order is the attacker's own cart purchase, not the listing order.
        var db = await fixture.CreateContextAsync();
        var persistedOrder = await db.Orders.AsNoTracking().SingleAsync(order => order.OrderId == orderId);
        Assert.Null(persistedOrder.ResaleListingId);

        // The listing was not transferred: it is still live, the seller still owns the asset,
        // and the attacker still cannot read it.
        var listing = await SendAsync(HttpMethod.Get, $"/api/v1/marketplace/listings/{listingId}", sellerToken);
        var listingBody = await ReadAsync(listing);
        Assert.True(
            listingBody.TryGetProperty("statusCode", out var listingStatus),
            $"listing detail failed: {listing.StatusCode} {listingBody}");
        Assert.Equal("Active", listingStatus.GetString());

        var sellerAsset = await SendAsync(HttpMethod.Get, $"/api/v1/ownership/assets/{assetId}", sellerToken);
        Assert.Equal(HttpStatusCode.OK, sellerAsset.StatusCode);

        var attackerAsset = await SendAsync(HttpMethod.Get, $"/api/v1/ownership/assets/{assetId}", attackerToken);
        Assert.Equal(HttpStatusCode.Forbidden, attackerAsset.StatusCode);

        var transfers = await db.OwnershipTransfers.AsNoTracking()
            .AnyAsync(transfer => transfer.ResaleListingId == Guid.Parse(listingId));
        Assert.False(transfers);
    }

    [Fact]
    public async Task Self_registered_asset_is_not_platform_origin_and_cannot_become_eligible()
    {
        var (sellerToken, _) = await fixture.RegisterAsync($"selfreg.{Guid.NewGuid():N}@techwise.test");
        var assetId = await fixture.RegisterAssetAsync(sellerToken);

        var db = await fixture.CreateContextAsync();
        var channel = await db.Purchases.AsNoTracking()
            .Where(purchase => purchase.ProductAssetId == assetId)
            .Select(purchase => purchase.AcquisitionChannelCode)
            .SingleAsync();

        Assert.Equal("SelfRegistered", channel);

        var create = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", sellerToken, new
        {
            productAssetId = assetId,
            title = "Self-registered resale attempt",
            askingPrice = 5000m
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var listingId = (await ReadAsync(create)).GetProperty("resaleListingId").GetString()!;

        Assert.Equal(
            HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/submit", sellerToken)).StatusCode);

        var evidence = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence", sellerToken, new
        {
            evidenceTypeCode = "OwnershipDocument",
            fileName = "ownership.pdf",
            contentType = "application/pdf",
            sizeBytes = 1024,
            storageReference = "test://ownership.pdf"
        });
        Assert.Equal(HttpStatusCode.Created, evidence.StatusCode);
        var evidenceId = (await ReadAsync(evidence)).GetProperty("evidenceSubmissionId").GetString()!;

        var reviewerEmail = $"selfreg.reviewer.{Guid.NewGuid():N}@techwise.test";
        var (_, reviewerId) = await fixture.RegisterAsync(reviewerEmail);
        await fixture.GrantRoleAsync(reviewerId, SqlServerFixture.RoleReviewer);
        var reviewerToken = await fixture.SignInAsync(reviewerEmail);

        Assert.Equal(
            HttpStatusCode.OK,
            (await SendAsync(
                HttpMethod.Post,
                $"/api/v1/marketplace/listings/{listingId}/evidence/{evidenceId}/assessment",
                reviewerToken,
                new { outcomeCode = "Accepted", detail = "Document is readable." })).StatusCode);

        var eligibility = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/eligibility", reviewerToken);
        Assert.Equal(HttpStatusCode.OK, eligibility.StatusCode);

        var body = await ReadAsync(eligibility);
        Assert.Equal("Ineligible", body.GetProperty("outcome").GetString());
        Assert.Contains(
            body.GetProperty("unmetRequirements").EnumerateArray(),
            requirement => requirement.GetString()!.Contains("platform-origin", StringComparison.OrdinalIgnoreCase));

        var publish = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/publish", sellerToken);
        Assert.Equal(HttpStatusCode.Conflict, publish.StatusCode);
    }
}
