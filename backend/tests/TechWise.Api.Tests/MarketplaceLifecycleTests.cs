using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace TechWise.Api.Tests;

/// <summary>
/// Exercises the whole second-life path against SQL Server: ownership validation, listing state
/// machine, evidence assessment, deterministic eligibility, publication, and ownership transfer with
/// masking of the previous holder.
/// </summary>
[Collection("sqlserver")]
public sealed class MarketplaceLifecycleTests(SqlServerFixture fixture)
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

    /// <summary>
    /// Buys a product through the real platform checkout so the resulting asset has genuine
    /// platform origin. Self-registration intentionally no longer satisfies resale eligibility.
    /// </summary>
    private async Task<Guid> BuyProductAsync(string token)
    {
        var productId = await FirstProductIdAsync();

        var add = await SendAsync(HttpMethod.Post, "/api/v1/commerce/cart/items", token, new
        {
            productId = Guid.Parse(productId),
            quantity = 1
        });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);

        var checkout = await SendAsync(HttpMethod.Post, "/api/v1/commerce/checkout", token, new
        {
            idempotencyKey = $"lifecycle-{Guid.NewGuid():N}",
            paymentMethodCode = "Online",
            deliveryAddress = "12 Lifecycle Street, Cairo, Egypt",
            simulatedOutcome = "success"
        });

        Assert.True(
            checkout.StatusCode == HttpStatusCode.OK,
            $"checkout failed: {checkout.StatusCode} {await checkout.Content.ReadAsStringAsync()}");

        var assets = await ReadAsync(await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", token));
        return Guid.Parse(assets.EnumerateArray()
            .First(asset => asset.GetProperty("productId").GetString() == productId)
            .GetProperty("productAssetId").GetString()!);
    }

    [Fact]
    public async Task Full_second_life_path_from_ownership_to_transfer()
    {
        // 1. A seller acquires an asset through the platform, which is the only origin that can
        // ever satisfy resale eligibility.
        var (sellerToken, _) = await fixture.RegisterAsync($"seller.{Guid.NewGuid():N}@techwise.test");
        var assetId = await BuyProductAsync(sellerToken);

        // 2. Another account cannot list that asset.
        var (intruderToken, _) = await fixture.RegisterAsync($"intruder.{Guid.NewGuid():N}@techwise.test");
        var intruderAttempt = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", intruderToken, new
        {
            productAssetId = assetId,
            title = "Not mine",
            askingPrice = 1000m
        });
        Assert.Equal(HttpStatusCode.Forbidden, intruderAttempt.StatusCode);

        // 3. The owner creates a draft.
        var create = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", sellerToken, new
        {
            productAssetId = assetId,
            title = "Lifecycle test listing",
            askingPrice = 25000m
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var listingId = (await ReadAsync(create)).GetProperty("resaleListingId").GetString()!;

        // 4. A draft cannot be published and cannot be transferred.
        var earlyPublish = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/publish", sellerToken);
        Assert.Equal(HttpStatusCode.Conflict, earlyPublish.StatusCode);

        var (buyerToken, _) = await fixture.RegisterAsync($"buyer.{Guid.NewGuid():N}@techwise.test");
        var earlyTransfer = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/transfer",
            buyerToken,
            new { purchaseOrderId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Conflict, earlyTransfer.StatusCode);

        // 5. Submit, then a duplicate submit is rejected by the state machine.
        var submit = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/submit", sellerToken);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        Assert.Equal("Submitted", (await ReadAsync(submit)).GetProperty("statusCode").GetString());

        var duplicate = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/submit", sellerToken);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        // 6. Evidence is submitted and moves the listing into review. Electronics declare serial
        // evidence and condition photographs as category requirements (Phase 9).
        var photo = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence", sellerToken, new
        {
            evidenceTypeCode = "ItemPhoto",
            fileName = "item.jpg",
            contentType = "image/jpeg",
            sizeBytes = 2048,
            storageReference = "test://item.jpg"
        });
        Assert.Equal(HttpStatusCode.Created, photo.StatusCode);
        var photoEvidenceId = (await ReadAsync(photo)).GetProperty("evidenceSubmissionId").GetString()!;

        var serial = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence", sellerToken, new
        {
            evidenceTypeCode = "SerialPhoto",
            fileName = "serial.jpg",
            contentType = "image/jpeg",
            sizeBytes = 2048,
            storageReference = "test://serial.jpg"
        });
        Assert.Equal(HttpStatusCode.Created, serial.StatusCode);
        var serialEvidenceId = (await ReadAsync(serial)).GetProperty("evidenceSubmissionId").GetString()!;

        var detail = await SendAsync(HttpMethod.Get, $"/api/v1/marketplace/listings/{listingId}", sellerToken);
        Assert.Equal("InReview", (await ReadAsync(detail)).GetProperty("statusCode").GetString());

        // 7. A customer cannot run the reviewer-only eligibility assessment.
        var forbiddenAssessment = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/eligibility", sellerToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAssessment.StatusCode);

        // 8. A reviewer accepts the evidence, then eligibility passes deterministically.
        var reviewerEmail = $"reviewer.{Guid.NewGuid():N}@techwise.test";
        var (_, reviewerId) = await fixture.RegisterAsync(reviewerEmail);
        await fixture.GrantRoleAsync(reviewerId, SqlServerFixture.RoleReviewer);
        var reviewerToken = await fixture.SignInAsync(reviewerEmail);

        foreach (var evidenceId in new[] { photoEvidenceId, serialEvidenceId })
        {
            var assessEvidence = await SendAsync(
                HttpMethod.Post,
                $"/api/v1/marketplace/listings/{listingId}/evidence/{evidenceId}/assessment",
                reviewerToken,
                new { outcomeCode = "Accepted", detail = "Evidence matches the recorded platform purchase." });
            Assert.Equal(HttpStatusCode.OK, assessEvidence.StatusCode);
        }

        // 8b. Electronics also declare condition grading as a category capability, so a platform
        // condition assessment is required before eligibility can pass.
        var condition = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/condition",
            reviewerToken,
            new { gradeCode = "Good", detail = "Physical condition reviewed against the submitted photographs." });
        Assert.True(
            condition.StatusCode == HttpStatusCode.OK,
            $"condition assessment failed: {condition.StatusCode} {await condition.Content.ReadAsStringAsync()}");

        var eligibility = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/eligibility", reviewerToken);
        Assert.True(
            eligibility.StatusCode == HttpStatusCode.OK,
            $"eligibility failed: {eligibility.StatusCode} {await eligibility.Content.ReadAsStringAsync()}");
        var eligibilityBody = await ReadAsync(eligibility);
        Assert.Equal("Eligible", eligibilityBody.GetProperty("outcome").GetString());
        Assert.NotEmpty(eligibilityBody.GetProperty("satisfiedRequirements").EnumerateArray());

        // 9. Publishes onto the public market.
        var publish = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/publish", sellerToken);
        Assert.True(
            publish.StatusCode == HttpStatusCode.OK,
            $"publish failed: {publish.StatusCode} {await publish.Content.ReadAsStringAsync()}");
        Assert.Equal("Active", (await ReadAsync(publish)).GetProperty("statusCode").GetString());

        var market = await fixture.Client.GetStringAsync("/api/v1/marketplace/listings");
        Assert.Contains(listingId, market, StringComparison.OrdinalIgnoreCase);

        // 9b. Re-assessment is allowed, but it must not unpublish a live listing. Regression for
        // eligibility silently moving an Active listing back to Eligible.
        var reassess = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/eligibility", reviewerToken);
        Assert.Equal(HttpStatusCode.OK, reassess.StatusCode);
        Assert.Equal("Eligible", (await ReadAsync(reassess)).GetProperty("outcome").GetString());

        var afterReassess = await SendAsync(HttpMethod.Get, $"/api/v1/marketplace/listings/{listingId}", sellerToken);
        var afterReassessBody = await ReadAsync(afterReassess);
        Assert.True(
            afterReassessBody.TryGetProperty("statusCode", out var afterReassessStatus),
            $"listing detail after re-assessment failed: {afterReassess.StatusCode} {afterReassessBody}");
        Assert.Equal("Active", afterReassessStatus.GetString());
        Assert.Contains(listingId, await fixture.Client.GetStringAsync("/api/v1/marketplace/listings"), StringComparison.OrdinalIgnoreCase);

        // 10. The marketplace purchase uses the same order/payment foundation. Transfer is then
        // gated on that paid order and marks the listing sold.
        var checkout = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/commerce/listings/{listingId}/checkout",
            buyerToken,
            new
            {
                idempotencyKey = $"market-{Guid.NewGuid():N}",
                paymentMethodCode = "Online",
                deliveryAddress = "44 Market Road, Giza, Egypt",
                simulatedOutcome = "success"
            });
        Assert.True(
            checkout.StatusCode == HttpStatusCode.OK,
            $"market checkout failed: {checkout.StatusCode} {await checkout.Content.ReadAsStringAsync()}");
        var checkoutBody = await ReadAsync(checkout);
        Assert.False(checkoutBody.GetProperty("ownershipCreated").GetBoolean());
        var orderId = checkoutBody.GetProperty("order").GetProperty("orderId").GetString()!;

        var transfer = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/transfer",
            buyerToken,
            new { purchaseOrderId = Guid.Parse(orderId) });
        Assert.True(
            transfer.StatusCode == HttpStatusCode.OK,
            $"transfer failed: {transfer.StatusCode} {await transfer.Content.ReadAsStringAsync()}");
        var transferBody = await ReadAsync(transfer);
        Assert.Equal("Sold", transferBody.GetProperty("listingStatus").GetString());
        Assert.NotEqual(
            transferBody.GetProperty("previousOwnershipPeriodId").GetString(),
            transferBody.GetProperty("newOwnershipPeriodId").GetString());

        // 11. The buyer now owns the asset; the previous holder is masked; age is preserved.
        var buyerAsset = await SendAsync(HttpMethod.Get, $"/api/v1/ownership/assets/{assetId}", buyerToken);
        Assert.Equal(HttpStatusCode.OK, buyerAsset.StatusCode);
        var buyerAssetBody = await ReadAsync(buyerAsset);
        Assert.True(buyerAssetBody.GetProperty("ownershipPeriodCount").GetInt32() >= 2);

        var holders = buyerAssetBody.GetProperty("ownershipHistory").EnumerateArray()
            .Select(period => period.GetProperty("holder").GetString())
            .ToList();
        Assert.Contains(holders, holder => holder is not null && holder.Contains("previous owner", StringComparison.OrdinalIgnoreCase));

        // The previous owner can no longer read the asset, and a sold listing cannot be transferred again.
        var sellerAsset = await SendAsync(HttpMethod.Get, $"/api/v1/ownership/assets/{assetId}", sellerToken);
        Assert.Equal(HttpStatusCode.Forbidden, sellerAsset.StatusCode);

        var secondTransfer = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/transfer",
            intruderToken,
            new { purchaseOrderId = Guid.Parse(orderId) });
        Assert.Equal(HttpStatusCode.Conflict, secondTransfer.StatusCode);
    }

    [Fact]
    public async Task Listing_an_asset_that_does_not_exist_is_rejected()
    {
        var (token, _) = await fixture.RegisterAsync($"ghost.{Guid.NewGuid():N}@techwise.test");

        var response = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", token, new
        {
            productAssetId = Guid.NewGuid(),
            title = "Ghost asset",
            askingPrice = 100m
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Another_users_asset_is_not_readable()
    {
        var (ownerToken, _) = await fixture.RegisterAsync($"owner.{Guid.NewGuid():N}@techwise.test");
        var assetId = await fixture.RegisterAssetAsync(ownerToken);

        var (otherToken, _) = await fixture.RegisterAsync($"other.{Guid.NewGuid():N}@techwise.test");

        var response = await SendAsync(HttpMethod.Get, $"/api/v1/ownership/assets/{assetId}", otherToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var timeline = await SendAsync(HttpMethod.Get, $"/api/v1/ownership/assets/{assetId}/timeline", otherToken);
        Assert.Equal(HttpStatusCode.Forbidden, timeline.StatusCode);
    }

    [Fact]
    public async Task Invalid_evidence_outcome_is_rejected()
    {
        var (sellerToken, _) = await fixture.RegisterAsync($"evseller.{Guid.NewGuid():N}@techwise.test");
        var assetId = await fixture.RegisterAssetAsync(sellerToken);

        var create = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", sellerToken, new
        {
            productAssetId = assetId,
            title = "Evidence validation",
            askingPrice = 900m
        });
        var listingId = (await ReadAsync(create)).GetProperty("resaleListingId").GetString()!;

        var evidence = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence", sellerToken, new
        {
            evidenceTypeCode = "Photo",
            fileName = "photo.jpg",
            contentType = "image/jpeg",
            sizeBytes = 512,
            storageReference = "test://photo.jpg"
        });
        var evidenceId = (await ReadAsync(evidence)).GetProperty("evidenceSubmissionId").GetString()!;

        var reviewerEmail = $"revinvalid.{Guid.NewGuid():N}@techwise.test";
        var (_, reviewerId) = await fixture.RegisterAsync(reviewerEmail);
        await fixture.GrantRoleAsync(reviewerId, SqlServerFixture.RoleReviewer);
        var reviewerToken = await fixture.SignInAsync(reviewerEmail);

        var response = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/evidence/{evidenceId}/assessment",
            reviewerToken,
            new { outcomeCode = "LooksLegit" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
