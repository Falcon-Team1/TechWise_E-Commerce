using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TechWise.Domain.Entities;

namespace TechWise.Api.Tests;

/// <summary>
/// Category-driven marketplace behaviour. Every non-electronics category used here is inserted into
/// the test database only and is labelled TEST-ONLY; no live catalogue product is fabricated.
/// </summary>
[Collection("sqlserver")]
public sealed class Phase9MarketplaceTests(SqlServerFixture fixture)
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

    private async Task<Guid> SeedTestProductAsync(
        string label,
        bool serialEvidence = false,
        bool editionEvidence = false,
        bool expiryEvidence = false,
        bool conditionGrading = false,
        bool resale = true)
    {
        var db = await fixture.CreateContextAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var now = DateTimeOffset.UtcNow;

        var category = new Category
        {
            CategoryCode = $"test_{label}_{suffix}",
            Name = $"TEST-ONLY {label}",
            DisplayOrder = 99,
            SupportsCompatibility = false,
            SupportsConditionGrading = conditionGrading,
            SupportsSerialEvidence = serialEvidence,
            SupportsExpiryOrShelfLife = expiryEvidence,
            SupportsEditionOrFormat = editionEvidence,
            SupportsResale = resale
        };

        var product = new Product
        {
            Name = $"TEST-ONLY {label} item {suffix}",
            BrandReference = "TechWise Test",
            ModelNumber = $"TEST-{suffix}",
            CategoryId = category.CategoryId,
            ReferencePrice = 500m,
            CurrencyCode = "EGP",
            StatusCode = ProductStatusCodeCodes.Published,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Categories.Add(category);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        return product.ProductId;
    }

    private async Task<Guid> BuyProductAsync(string token, Guid productId)
    {
        var add = await SendAsync(HttpMethod.Post, "/api/v1/commerce/cart/items", token, new
        {
            productId,
            quantity = 1
        });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);

        var checkout = await SendAsync(HttpMethod.Post, "/api/v1/commerce/checkout", token, new
        {
            idempotencyKey = $"phase9-{Guid.NewGuid():N}",
            paymentMethodCode = "Online",
            deliveryAddress = "9 Category Lane, Cairo, Egypt",
            simulatedOutcome = "success"
        });
        Assert.True(
            checkout.StatusCode == HttpStatusCode.OK,
            $"checkout failed: {checkout.StatusCode} {await checkout.Content.ReadAsStringAsync()}");

        var assets = await ReadAsync(await SendAsync(HttpMethod.Get, "/api/v1/ownership/assets", token));
        return Guid.Parse(assets.EnumerateArray()
            .First(asset => asset.GetProperty("productId").GetString() == productId.ToString())
            .GetProperty("productAssetId").GetString()!);
    }

    private async Task<JsonElement> CreateListingAsync(
        string token,
        Guid assetId,
        string? sealConditionCode = null)
    {
        var create = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", token, new
        {
            productAssetId = assetId,
            title = "Category policy listing",
            askingPrice = 300m,
            sealConditionCode
        });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        return await ReadAsync(create);
    }

    private async Task<string> MakeReviewerAsync()
    {
        var email = $"phase9.reviewer.{Guid.NewGuid():N}@techwise.test";
        var (_, reviewerId) = await fixture.RegisterAsync(email);
        await fixture.GrantRoleAsync(reviewerId, SqlServerFixture.RoleReviewer);
        return await fixture.SignInAsync(email);
    }

    private async Task<string> SubmitEvidenceAsync(string sellerToken, string listingId, string evidenceType)
    {
        var evidence = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/evidence",
            sellerToken,
            new
            {
                evidenceTypeCode = evidenceType,
                fileName = $"{evidenceType}.jpg",
                contentType = "image/jpeg",
                sizeBytes = 1024,
                storageReference = $"test://{evidenceType}-{Guid.NewGuid():N}.jpg"
            });

        Assert.Equal(HttpStatusCode.Created, evidence.StatusCode);
        return (await ReadAsync(evidence)).GetProperty("evidenceSubmissionId").GetString()!;
    }

    private async Task AcceptEvidenceAsync(string reviewerToken, string listingId, string evidenceId)
    {
        var assessment = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/evidence/{evidenceId}/assessment",
            reviewerToken,
            new { outcomeCode = "Accepted", detail = "Evidence matches the TEST-ONLY item." });

        Assert.Equal(HttpStatusCode.OK, assessment.StatusCode);
    }

    private async Task SubmitListingAsync(string sellerToken, string listingId) =>
        Assert.Equal(
            HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/submit", sellerToken)).StatusCode);

    /// <summary>
    /// Books declare edition/format evidence but no serial number and no condition grading, so the
    /// checklist is genuinely simpler than electronics while resale and transfer still work.
    /// </summary>
    [Fact]
    public async Task Book_listing_uses_simpler_evidence_and_can_transfer_ownership()
    {
        var productId = await SeedTestProductAsync("book", editionEvidence: true);
        var (sellerToken, _) = await fixture.RegisterAsync($"phase9.book.{Guid.NewGuid():N}@techwise.test");
        var assetId = await BuyProductAsync(sellerToken, productId);

        var create = await CreateListingAsync(sellerToken, assetId);
        var listingId = create.GetProperty("resaleListingId").GetString()!;

        var reviewerToken = await MakeReviewerAsync();
        await SubmitListingAsync(sellerToken, listingId);

        var detail = await ReadAsync(await SendAsync(
            HttpMethod.Get,
            $"/api/v1/marketplace/listings/{listingId}",
            reviewerToken));
        var checklist = detail.GetProperty("categoryEvidenceChecklist").EnumerateArray()
            .Select(item => item.GetProperty("evidenceTypeCode").GetString())
            .ToList();

        Assert.Contains("ItemPhoto", checklist);
        Assert.Contains("EditionOrFormat", checklist);
        Assert.DoesNotContain("SerialPhoto", checklist);
        Assert.True(detail.GetProperty("resaleAllowed").GetBoolean());
        Assert.False(detail.GetProperty("requiresSealedItem").GetBoolean());

        await AcceptEvidenceAsync(reviewerToken, listingId, await SubmitEvidenceAsync(sellerToken, listingId, "ItemPhoto"));
        await AcceptEvidenceAsync(reviewerToken, listingId, await SubmitEvidenceAsync(sellerToken, listingId, "EditionOrFormat"));

        var eligibility = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/eligibility",
            reviewerToken);
        Assert.Equal(HttpStatusCode.OK, eligibility.StatusCode);
        Assert.Equal("Eligible", (await ReadAsync(eligibility)).GetProperty("outcome").GetString());

        var publish = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/publish", sellerToken);
        Assert.True(
            publish.StatusCode == HttpStatusCode.OK,
            $"publish failed: {publish.StatusCode} {await publish.Content.ReadAsStringAsync()}");

        var (buyerToken, _) = await fixture.RegisterAsync($"phase9.bookbuyer.{Guid.NewGuid():N}@techwise.test");
        var checkout = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/commerce/listings/{listingId}/checkout",
            buyerToken,
            new
            {
                idempotencyKey = $"phase9-market-{Guid.NewGuid():N}",
                paymentMethodCode = "Online",
                deliveryAddress = "10 Category Lane, Giza, Egypt",
                simulatedOutcome = "success"
            });
        Assert.Equal(HttpStatusCode.OK, checkout.StatusCode);
        var orderId = (await ReadAsync(checkout)).GetProperty("order").GetProperty("orderId").GetString()!;

        var transfer = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/transfer",
            buyerToken,
            new { purchaseOrderId = Guid.Parse(orderId) });
        Assert.Equal(HttpStatusCode.OK, transfer.StatusCode);
        Assert.Equal("Sold", (await ReadAsync(transfer)).GetProperty("listingStatus").GetString());

        var buyerAsset = await SendAsync(HttpMethod.Get, $"/api/v1/ownership/assets/{assetId}", buyerToken);
        Assert.Equal(HttpStatusCode.OK, buyerAsset.StatusCode);
    }

    /// <summary>
    /// Beauty is consumption-sensitive: an opened item cannot be listed at all.
    /// </summary>
    [Fact]
    public async Task Opened_beauty_item_is_refused_at_listing_creation()
    {
        var productId = await SeedTestProductAsync("beauty", expiryEvidence: true);
        var (sellerToken, _) = await fixture.RegisterAsync($"phase9.beautyopen.{Guid.NewGuid():N}@techwise.test");
        var assetId = await BuyProductAsync(sellerToken, productId);

        var response = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", sellerToken, new
        {
            productAssetId = assetId,
            title = "Opened cosmetics",
            askingPrice = 100m,
            sealConditionCode = "Opened"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("sealed_item_required", (await ReadAsync(response)).GetProperty("code").GetString());
    }

    /// <summary>
    /// Sealed beauty items are allowed, but approval requires expiry/batch evidence in addition to
    /// photographs. The first eligibility pass is honestly Incomplete, not Eligible.
    /// </summary>
    [Fact]
    public async Task Sealed_beauty_item_requires_expiry_evidence_before_eligibility()
    {
        var productId = await SeedTestProductAsync("beautysealed", expiryEvidence: true);
        var (sellerToken, _) = await fixture.RegisterAsync($"phase9.beautysealed.{Guid.NewGuid():N}@techwise.test");
        var assetId = await BuyProductAsync(sellerToken, productId);

        var create = await CreateListingAsync(sellerToken, assetId, "Unopened");
        var listingId = create.GetProperty("resaleListingId").GetString()!;

        var reviewerToken = await MakeReviewerAsync();
        await SubmitListingAsync(sellerToken, listingId);
        await AcceptEvidenceAsync(reviewerToken, listingId, await SubmitEvidenceAsync(sellerToken, listingId, "ItemPhoto"));

        var incomplete = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/eligibility",
            reviewerToken);
        Assert.Equal(HttpStatusCode.OK, incomplete.StatusCode);
        var incompleteBody = await ReadAsync(incomplete);
        Assert.Equal("Incomplete", incompleteBody.GetProperty("outcome").GetString());
        Assert.Contains(
            incompleteBody.GetProperty("unmetRequirements").EnumerateArray(),
            requirement => requirement.GetString()!.Contains("Expiry", StringComparison.OrdinalIgnoreCase));

        await AcceptEvidenceAsync(reviewerToken, listingId, await SubmitEvidenceAsync(sellerToken, listingId, "ExpiryOrBatch"));

        var eligible = await SendAsync(
            HttpMethod.Post,
            $"/api/v1/marketplace/listings/{listingId}/eligibility",
            reviewerToken);
        Assert.Equal(HttpStatusCode.OK, eligible.StatusCode);
        Assert.Equal("Eligible", (await ReadAsync(eligible)).GetProperty("outcome").GetString());
    }

    /// <summary>A category that declares resale unsupported cannot be listed at all.</summary>
    [Fact]
    public async Task Category_without_resale_capability_is_refused()
    {
        var productId = await SeedTestProductAsync("blocked", resale: false);
        var (sellerToken, _) = await fixture.RegisterAsync($"phase9.blocked.{Guid.NewGuid():N}@techwise.test");
        var assetId = await BuyProductAsync(sellerToken, productId);

        var response = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", sellerToken, new
        {
            productAssetId = assetId,
            title = "Unsafe resale",
            askingPrice = 200m
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("resale_not_supported", (await ReadAsync(response)).GetProperty("code").GetString());
    }

    /// <summary>Electronics keep the stronger item + serial evidence checklist.</summary>
    [Fact]
    public async Task Electronics_checklist_requires_photographs_and_serial_evidence()
    {
        using var catalogue = JsonDocument.Parse(
            await fixture.Client.GetStringAsync("/api/v1/catalog/products?category=laptops&page=1&pageSize=1"));
        var productId = Guid.Parse(catalogue.RootElement.GetProperty("items")[0]
            .GetProperty("product").GetProperty("productId").GetString()!);

        var (sellerToken, _) = await fixture.RegisterAsync($"phase9.electronics.{Guid.NewGuid():N}@techwise.test");
        var assetId = await BuyProductAsync(sellerToken, productId);
        var create = await CreateListingAsync(sellerToken, assetId);
        var listingId = create.GetProperty("resaleListingId").GetString()!;

        var detail = await ReadAsync(await SendAsync(
            HttpMethod.Get,
            $"/api/v1/marketplace/listings/{listingId}",
            sellerToken));

        var checklist = detail.GetProperty("categoryEvidenceChecklist").EnumerateArray().ToList();
        var types = checklist.Select(item => item.GetProperty("evidenceTypeCode").GetString()).ToList();

        Assert.Contains("ItemPhoto", types);
        Assert.Contains("SerialPhoto", types);
        Assert.DoesNotContain("EditionOrFormat", types);
        Assert.All(checklist, item => Assert.False(item.GetProperty("isSatisfied").GetBoolean()));
        Assert.Equal("NotApplicable", detail.GetProperty("sealConditionCode").GetString());
    }
}
