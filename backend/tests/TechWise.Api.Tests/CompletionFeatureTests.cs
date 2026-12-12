using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace TechWise.Api.Tests;

/// <summary>
/// Compare, reviewer queue, evidence file transfer, and administrative role management, exercised over
/// HTTP against the real SQL Server schema.
/// </summary>
[Collection("sqlserver")]
public sealed class CompletionFeatureTests(SqlServerFixture fixture)
{
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (content is not null)
        {
            request.Content = content;
        }

        return await fixture.Client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private static async Task<IReadOnlyList<string>> ProductIdsAsync(
        SqlServerFixture fixture,
        int count,
        string? category = null)
    {
        var categoryFilter = category is null ? string.Empty : $"&category={category}";

        using var document = JsonDocument.Parse(
            await fixture.Client.GetStringAsync($"/api/v1/catalog/products?page=1&pageSize={count}{categoryFilter}"));

        return document.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("product").GetProperty("productId").GetString()!)
            .ToList();
    }

    private async Task<string> ReviewerTokenAsync()
    {
        var email = $"review.completion.{Guid.NewGuid():N}@techwise.test";
        var (_, userId) = await fixture.RegisterAsync(email);
        await fixture.GrantRoleAsync(userId, SqlServerFixture.RoleReviewer);
        return await fixture.SignInAsync(email);
    }

    private async Task<string> AdministratorTokenAsync()
    {
        var email = $"admin.completion.{Guid.NewGuid():N}@techwise.test";
        var (_, userId) = await fixture.RegisterAsync(email);
        await fixture.GrantRoleAsync(userId, "Administrator");
        return await fixture.SignInAsync(email);
    }

    // ---------------------------------------------------------------- comparison

    [Fact]
    public async Task Compare_aligns_two_products_from_stored_facts()
    {
        var ids = await ProductIdsAsync(fixture, 2, "laptops");
        Assert.Equal(2, ids.Count);

        var response = await fixture.Client.GetAsync($"/api/v1/compare?ids={ids[0]},{ids[1]}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadAsync(response);
        Assert.Equal(2, body.GetProperty("products").GetArrayLength());

        var attributes = body.GetProperty("attributes").EnumerateArray().ToList();
        Assert.Contains(attributes, item => item.GetProperty("group").GetString() == "Specifications");
        Assert.Contains(attributes, item => item.GetProperty("group").GetString() == "Trust and provenance");
        Assert.Contains(attributes, item => item.GetProperty("group").GetString() == "Compatibility");

        // At least one row must be marked as differing for a genuine comparison.
        Assert.Contains(attributes, item => item.GetProperty("hasDifference").GetBoolean());
        Assert.All(attributes, item =>
            Assert.Equal(2, item.GetProperty("values").GetArrayLength()));
    }

    [Fact]
    public async Task Compare_rejects_a_single_product_and_unknown_identifiers()
    {
        var ids = await ProductIdsAsync(fixture, 1);

        var single = await fixture.Client.GetAsync($"/api/v1/compare?ids={ids[0]}");
        Assert.Equal(HttpStatusCode.BadRequest, single.StatusCode);
        Assert.Equal("invalid_product_count", (await ReadAsync(single)).GetProperty("code").GetString());

        var other = (await ProductIdsAsync(fixture, 2, "laptops"))[1];
        var unknown = await fixture.Client.GetAsync($"/api/v1/compare?ids={other},{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        var malformed = await fixture.Client.GetAsync("/api/v1/compare?ids=not-a-guid,also-bad");
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("invalid_product_ids", (await ReadAsync(malformed)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Compare_rejects_products_from_different_categories()
    {
        var laptop = (await ProductIdsAsync(fixture, 1, "laptops"))[0];
        var washingMachine = (await ProductIdsAsync(fixture, 1, "washing_machines"))[0];

        var response = await fixture.Client.GetAsync($"/api/v1/compare?ids={laptop},{washingMachine}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal("different_categories", body.GetProperty("code").GetString());
        Assert.Contains("same category", body.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    // -------------------------------------------------------------- review queue

    [Fact]
    public async Task Review_queue_is_reviewer_only()
    {
        var (customerToken, _) = await fixture.RegisterAsync($"queue.customer.{Guid.NewGuid():N}@techwise.test");

        var forbidden = await SendAsync(HttpMethod.Get, "/api/v1/marketplace/review-queue", customerToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var anonymous = await fixture.Client.GetAsync("/api/v1/marketplace/review-queue");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var reviewerToken = await ReviewerTokenAsync();
        var allowed = await SendAsync(HttpMethod.Get, "/api/v1/marketplace/review-queue", reviewerToken);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    // ------------------------------------------------------------- evidence files

    private static MultipartFormDataContent PdfForm(string name)
    {
        var bytes = Encoding.ASCII.GetBytes("%PDF-1.4\n% test evidence\n")
            .Concat(Enumerable.Repeat((byte)0x20, 200))
            .ToArray();

        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

        return new MultipartFormDataContent
        {
            { content, "file", name },
            { new StringContent("Receipt"), "evidenceTypeCode" }
        };
    }

    private async Task<(string SellerToken, string ListingId)> ListingWithEvidenceAsync()
    {
        var (sellerToken, _) = await fixture.RegisterAsync($"evidence.seller.{Guid.NewGuid():N}@techwise.test");
        var assetId = await fixture.RegisterAssetAsync(sellerToken);

        var create = await SendAsync(HttpMethod.Post, "/api/v1/marketplace/listings", sellerToken,
            JsonContent.Create(new { productAssetId = assetId, title = "Evidence upload", askingPrice = 12000m }));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var listingId = (await ReadAsync(create)).GetProperty("resaleListingId").GetString()!;

        var submit = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/submit", sellerToken);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);

        return (sellerToken, listingId);
    }

    [Fact]
    public async Task Evidence_upload_is_validated_and_accessible_only_to_the_owner_and_reviewers()
    {
        var (sellerToken, listingId) = await ListingWithEvidenceAsync();

        using var form = PdfForm("receipt.pdf");

        var upload = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence/file", sellerToken, form);
        Assert.True(upload.StatusCode == HttpStatusCode.Created, await upload.Content.ReadAsStringAsync());

        var uploaded = await ReadAsync(upload);
        var submissionId = uploaded.GetProperty("evidenceSubmissionId").GetString()!;
        var itemIds = uploaded.GetProperty("itemIds").EnumerateArray().Select(item => item.GetString()).ToList();
        Assert.Single(itemIds);

        var detail = await SendAsync(HttpMethod.Get, $"/api/v1/marketplace/listings/{listingId}", sellerToken);
        var detailBody = await ReadAsync(detail);
        Assert.True(
            detailBody.TryGetProperty("evidence", out var evidenceItems),
            $"listing detail failed: {detail.StatusCode} {detailBody}");
        var evidence = evidenceItems.EnumerateArray().ToList();
        Assert.Single(evidence);
        Assert.Equal(submissionId, evidence[0].GetProperty("evidenceSubmissionId").GetString());

        var filePath = $"/api/v1/marketplace/listings/{listingId}/evidence/{itemIds[0]}/file";

        var sellerDownload = await SendAsync(HttpMethod.Get, filePath, sellerToken);
        Assert.Equal(HttpStatusCode.OK, sellerDownload.StatusCode);
        Assert.Equal("application/pdf", sellerDownload.Content.Headers.ContentType?.MediaType);

        var reviewerToken = await ReviewerTokenAsync();
        var reviewerDownload = await SendAsync(HttpMethod.Get, filePath, reviewerToken);
        Assert.Equal(HttpStatusCode.OK, reviewerDownload.StatusCode);

        var (otherToken, _) = await fixture.RegisterAsync($"evidence.other.{Guid.NewGuid():N}@techwise.test");
        var otherDownload = await SendAsync(HttpMethod.Get, filePath, otherToken);
        Assert.Equal(HttpStatusCode.Forbidden, otherDownload.StatusCode);

        using var otherForm = PdfForm("receipt.pdf");
        var otherUpload = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence/file", otherToken, otherForm);
        Assert.Equal(HttpStatusCode.Forbidden, otherUpload.StatusCode);

        var missing = await SendAsync(HttpMethod.Get, $"/api/v1/marketplace/listings/{listingId}/evidence/{Guid.NewGuid()}/file", sellerToken);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Evidence_upload_rejects_unsupported_content_and_oversized_files()
    {
        var (sellerToken, listingId) = await ListingWithEvidenceAsync();

        using var executable = new MultipartFormDataContent
        {
            { new ByteArrayContent([0x4D, 0x5A, 0x90, 0x00]), "file", "malware.exe" },
            { new StringContent("Other"), "evidenceTypeCode" }
        };

        var rejected = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence/file", sellerToken, executable);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("unsupported_file_type", (await ReadAsync(rejected)).GetProperty("code").GetString());

        // The test host configures a 2 KiB limit.
        var large = Encoding.ASCII.GetBytes("%PDF-1.4\n").Concat(Enumerable.Repeat((byte)0x20, 4096)).ToArray();

        using var oversized = new MultipartFormDataContent
        {
            { new ByteArrayContent(large), "file", "large.pdf" },
            { new StringContent("Receipt"), "evidenceTypeCode" }
        };

        var tooLarge = await SendAsync(HttpMethod.Post, $"/api/v1/marketplace/listings/{listingId}/evidence/file", sellerToken, oversized);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
    }

    // ----------------------------------------------------------- administration

    [Fact]
    public async Task Role_management_is_administrator_only_and_cannot_self_escalate()
    {
        var (customerToken, customerId) = await fixture.RegisterAsync($"admin.target.{Guid.NewGuid():N}@techwise.test");

        var forbidden = await SendAsync(HttpMethod.Get, "/api/v1/admin/users", customerToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var anonymousGrant = await SendAsync(HttpMethod.Post, $"/api/v1/admin/users/{customerId}/roles", null,
            JsonContent.Create(new { roleCode = "Reviewer" }));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousGrant.StatusCode);

        var adminEmail = $"admin.root.{Guid.NewGuid():N}@techwise.test";
        var (_, adminId) = await fixture.RegisterAsync(adminEmail);
        await fixture.GrantRoleAsync(adminId, "Administrator");
        var adminToken = await fixture.SignInAsync(adminEmail);

        var grant = await SendAsync(HttpMethod.Post, $"/api/v1/admin/users/{customerId}/roles", adminToken,
            JsonContent.Create(new { roleCode = "Reviewer" }));
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
        Assert.Contains("Reviewer", (await ReadAsync(grant)).GetProperty("roles").EnumerateArray().Select(item => item.GetString()));

        var self = await SendAsync(HttpMethod.Post, $"/api/v1/admin/users/{adminId}/roles", adminToken,
            JsonContent.Create(new { roleCode = "Administrator" }));
        Assert.Equal(HttpStatusCode.Conflict, self.StatusCode);
        Assert.Equal("self_escalation_refused", (await ReadAsync(self)).GetProperty("code").GetString());

        var revoke = await SendAsync(HttpMethod.Delete, $"/api/v1/admin/users/{customerId}/roles/Reviewer", adminToken);
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        Assert.DoesNotContain("Reviewer", (await ReadAsync(revoke)).GetProperty("roles").EnumerateArray().Select(item => item.GetString()));
    }
}
