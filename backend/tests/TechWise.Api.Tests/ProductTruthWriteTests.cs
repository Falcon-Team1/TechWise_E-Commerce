using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TechWise.Application.ProductTruth;
using TechWise.Domain.Entities;

namespace TechWise.Api.Tests;

/// <summary>
/// Proves that product truth writes are role-gated, validated, sourced, evidence-linked, and that a
/// recorded conflict keeps both values instead of silently picking a winner.
/// </summary>
[Collection("sqlserver")]
public sealed class ProductTruthWriteTests(SqlServerFixture fixture)
{
    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private async Task<string> ReviewerTokenAsync()
    {
        var email = $"truth.reviewer.{Guid.NewGuid():N}@techwise.test";
        var (_, userId) = await fixture.RegisterAsync(email);
        await fixture.GrantRoleAsync(userId, SqlServerFixture.RoleReviewer);
        return await fixture.SignInAsync(email);
    }

    private async Task<HttpResponseMessage> PostAsync<T>(
        string url,
        T payload,
        string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await fixture.Client.SendAsync(request);
    }

    private async Task<Guid> FirstProductIdAsync()
    {
        using var document = JsonDocument.Parse(
            await fixture.Client.GetStringAsync("/api/v1/catalog/products?category=laptops&page=1&pageSize=1"));

        return Guid.Parse(document.RootElement
            .GetProperty("items")[0]
            .GetProperty("product")
            .GetProperty("productId")
            .GetString()!);
    }

    private static object Fact(
        string factName,
        string value,
        string sourceReference,
        Guid? evidenceSubmissionId = null) => new
        {
            factName,
            attributeCode = (string?)null,
            textValue = value,
            numericValue = (decimal?)null,
            booleanValue = (bool?)null,
            unitCode = (string?)null,
            producerTypeCode = ProducerTypeCodes.Reviewer,
            verificationStatusCode = VerificationStatusCodes.SourceAttributed,
            confidenceLevelCode = ConfidenceLevelCodes.Medium,
            source = new
            {
                sourceTypeCode = ProductSourceTypeCodes.PlatformInspection,
                sourceReference,
                publisherName = "TechWise test",
                url = (string?)null
            },
            evidenceSubmissionId
        };

    private static JsonElement FindFact(JsonElement truth, Guid factId) =>
        truth.GetProperty("facts").EnumerateArray()
            .Single(fact => Guid.Parse(fact.GetProperty("productFactId").GetString()!) == factId);

    [Fact]
    public async Task Reviewer_can_ingest_a_sourced_fact_but_AI_cannot_be_marked_verified()
    {
        var token = await ReviewerTokenAsync();
        var productId = await FirstProductIdAsync();
        var sourceReference = $"truth-test-{Guid.NewGuid():N}";

        var response = await PostAsync(
            $"/api/v1/product-truth/products/{productId}/facts",
            Fact("Test observation", "Recorded value", sourceReference),
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var ingested = await ReadAsync(response);
        Assert.True(ingested.GetProperty("created").GetBoolean());
        var factId = Guid.Parse(ingested.GetProperty("productFactId").GetString()!);

        var aiResponse = await PostAsync(
            $"/api/v1/product-truth/products/{productId}/facts",
            new
            {
                factName = "AI claim",
                attributeCode = (string?)null,
                textValue = "Generated value",
                numericValue = (decimal?)null,
                booleanValue = (bool?)null,
                unitCode = (string?)null,
                producerTypeCode = ProducerTypeCodes.AiGenerated,
                verificationStatusCode = VerificationStatusCodes.PlatformVerified,
                confidenceLevelCode = ConfidenceLevelCodes.Low,
                source = new
                {
                    sourceTypeCode = ProductSourceTypeCodes.AiGenerated,
                    sourceReference = $"ai-test-{Guid.NewGuid():N}",
                    publisherName = (string?)null,
                    url = (string?)null
                },
                evidenceSubmissionId = (Guid?)null
            },
            token);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, aiResponse.StatusCode);
        var rejected = await ReadAsync(aiResponse);
        Assert.Equal(ProductTruthErrorCodes.InvalidVocabulary, rejected.GetProperty("code").GetString());

        var truthResponse = await fixture.Client.GetAsync($"/api/v1/catalog/products/{productId}/truth");
        Assert.Equal(HttpStatusCode.OK, truthResponse.StatusCode);
        var saved = FindFact(await ReadAsync(truthResponse), factId);

        Assert.Equal("Recorded value", saved.GetProperty("value").GetString());
        Assert.Equal(ConfidenceLevelCodes.Medium, saved.GetProperty("confidenceLevel").GetString());
        Assert.Equal(sourceReference, saved.GetProperty("sourceReference").GetString());
        Assert.False(saved.GetProperty("isDemoData").GetBoolean());
    }

    [Fact]
    public async Task Recorded_conflict_keeps_both_values()
    {
        var token = await ReviewerTokenAsync();
        var productId = await FirstProductIdAsync();
        var stamp = Guid.NewGuid().ToString("N");

        var firstResponse = await PostAsync(
            $"/api/v1/product-truth/products/{productId}/facts",
            Fact("Conflicted observation", "First value", $"conflict-a-{stamp}"),
            token);
        var secondResponse = await PostAsync(
            $"/api/v1/product-truth/products/{productId}/facts",
            Fact("Conflicted observation", "Second value", $"conflict-b-{stamp}"),
            token);

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        var firstId = Guid.Parse((await ReadAsync(firstResponse)).GetProperty("productFactId").GetString()!);
        var secondId = Guid.Parse((await ReadAsync(secondResponse)).GetProperty("productFactId").GetString()!);

        var conflictResponse = await PostAsync(
            $"/api/v1/product-truth/products/{productId}/facts/{firstId}/conflicts",
            new { otherProductFactId = secondId, description = "Sources disagree on the recorded value." },
            token);

        Assert.Equal(HttpStatusCode.Created, conflictResponse.StatusCode);

        var truthResponse = await fixture.Client.GetAsync($"/api/v1/catalog/products/{productId}/truth");
        var truth = await ReadAsync(truthResponse);
        var conflict = truth.GetProperty("conflicts").EnumerateArray()
            .Single(item => item.GetProperty("otherFactId").GetString() == secondId.ToString());

        Assert.Equal("Second value", conflict.GetProperty("otherValue").GetString());
        Assert.Equal("Sources disagree on the recorded value.", conflict.GetProperty("description").GetString());
        Assert.Single(FindFact(truth, firstId).GetProperty("conflicts").EnumerateArray());
        Assert.Equal("First value", FindFact(truth, firstId).GetProperty("value").GetString());
        Assert.Equal("Second value", FindFact(truth, secondId).GetProperty("value").GetString());
    }

    [Fact]
    public async Task Evidence_submission_is_linked_to_the_recorded_fact()
    {
        var token = await ReviewerTokenAsync();
        var productId = await FirstProductIdAsync();
        var (customerToken, customerId) = await fixture.RegisterAsync($"truth.owner.{Guid.NewGuid():N}@techwise.test");
        var assetId = await fixture.RegisterAssetAsync(customerToken);

        var db = await fixture.CreateContextAsync();
        var submission = new EvidenceSubmission
        {
            EvidenceSubmissionId = Guid.CreateVersion7(),
            ProductAssetId = assetId,
            SubmittedByUserId = customerId,
            SubmittedAt = DateTimeOffset.UtcNow,
            ReviewStatusCode = "Submitted",
            PurposeCode = EvidencePurposeCodes.ListingEligibility
        };
        db.EvidenceSubmissions.Add(submission);
        db.EvidenceItems.Add(new EvidenceItem
        {
            EvidenceSubmissionId = submission.EvidenceSubmissionId,
            EvidenceTypeCode = EvidenceTypeCodes.Receipt,
            FileName = "truth-evidence.pdf",
            ContentType = "application/pdf",
            SizeBytes = 1024,
            StorageReference = "dev://truth-evidence.pdf",
            UploadedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        var response = await PostAsync(
            $"/api/v1/product-truth/products/{productId}/facts",
            Fact(
                "Evidence-backed observation",
                "Evidence value",
                $"evidence-{Guid.NewGuid():N}",
                submission.EvidenceSubmissionId),
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var factId = Guid.Parse((await ReadAsync(response)).GetProperty("productFactId").GetString()!);

        var truthResponse = await fixture.Client.GetAsync($"/api/v1/catalog/products/{productId}/truth");
        var evidence = FindFact(await ReadAsync(truthResponse), factId)
            .GetProperty("evidence").EnumerateArray().Single();

        Assert.Equal("truth-evidence.pdf", evidence.GetProperty("fileName").GetString());
        Assert.Equal(EvidenceTypeCodes.Receipt, evidence.GetProperty("evidenceTypeCode").GetString());
    }

    [Fact]
    public async Task Customer_cannot_ingest_product_truth()
    {
        var email = $"truth.customer.{Guid.NewGuid():N}@techwise.test";
        await fixture.RegisterAsync(email);
        var token = await fixture.SignInAsync(email);
        var productId = await FirstProductIdAsync();

        var response = await PostAsync(
            $"/api/v1/product-truth/products/{productId}/facts",
            Fact("Unauthorised", "Should not be stored", $"unauthorised-{Guid.NewGuid():N}"),
            token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
