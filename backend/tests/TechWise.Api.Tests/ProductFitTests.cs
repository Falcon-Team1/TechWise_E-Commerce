using Microsoft.Extensions.Logging.Abstractions;
using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Catalog;
using TechWise.Application.Decision;
using TechWise.Application.Validation;
using TechWise.Infrastructure.Decision;

namespace TechWise.Api.Tests;

/// <summary>
/// Guards the single-product fit check. The backend owns the questions and the verdict; the
/// provider may only upgrade the prose, and only when its output is grounded in supplied facts.
/// </summary>
public sealed class ProductFitTests
{
    private static readonly Guid LaptopId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid HeadphoneId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    [Fact]
    public async Task Strong_fit_is_scored_and_labelled_as_stated_preferences()
    {
        var service = CreateService(Laptop(), content: null);

        var result = await service.EvaluateAsync(LaptopId, Answers(
            ("ram", "min_16"),
            ("storage", "min_512"),
            ("screen", "min_14"),
            ("weight", "max_2kg"),
            ("budget", "2000")));

        Assert.True(result.ShowMatchPercent);
        Assert.Equal(100, result.MatchPercent);
        Assert.Equal("Strong match with your stated preferences", result.MatchLabel);
        Assert.Equal(5, result.Evaluable);
        Assert.Equal(100, result.EvidenceCoveragePercent);
        Assert.Equal("deterministic-engine", result.GeneratedBy);
        Assert.Contains("Strong match with your stated preferences", result.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_must_have_evidence_suppresses_the_score()
    {
        var service = CreateService(Headphone(), content: null);

        var result = await service.EvaluateAsync(HeadphoneId, Answers(("noise", "need_anc")));

        Assert.False(result.ShowMatchPercent);
        Assert.Equal("Not enough recorded evidence", result.MatchLabel);
        Assert.Equal(0, result.Evaluable);
        Assert.Single(result.Unknown);
        Assert.Contains("does not", result.Summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Failed_must_have_suppresses_the_score_even_when_other_answers_fit()
    {
        var service = CreateService(Laptop(), content: null);

        var result = await service.EvaluateAsync(LaptopId, Answers(
            ("ram", "min_16"),
            ("storage", "min_512"),
            ("screen", "min_14"),
            ("weight", "max_1_5kg"),
            ("budget", "2000")));

        Assert.False(result.ShowMatchPercent);
        Assert.Equal(0, result.MatchPercent);
        Assert.Equal("Does not meet a must-have", result.MatchLabel);
        Assert.Single(result.DoesNotFit);
        Assert.Equal(4, result.Fits.Count);
    }

    [Fact]
    public async Task Grounded_provider_narrative_upgrades_the_summary_only()
    {
        var service = CreateService(
            Laptop(),
            "{\"summary\":\"The recorded memory, storage and screen meet your stated minimums, and the weight is within the daily carry limit.\"}");

        var explanation = await service.ExplainAsync(LaptopId, Answers(
            ("ram", "min_16"),
            ("storage", "min_512"),
            ("screen", "min_14"),
            ("weight", "max_2kg"),
            ("budget", "2000")));

        Assert.Equal("ai-assisted+fit-explanation", explanation.GeneratedBy);
        Assert.Null(explanation.FallbackReason);
    }

    [Fact]
    public async Task Ungrounded_provider_narrative_is_rejected_and_the_deterministic_summary_kept()
    {
        var service = CreateService(
            Laptop(),
            "{\"summary\":\"The laptop costs 999 GBP and scores 100 percent, so it is a confident buy today.\"}");

        var explanation = await service.ExplainAsync(LaptopId, Answers(
            ("ram", "min_16"),
            ("storage", "min_512"),
            ("screen", "min_14"),
            ("weight", "max_2kg"),
            ("budget", "2000")));

        Assert.Equal("deterministic-engine", explanation.GeneratedBy);
        Assert.NotNull(explanation.FallbackReason);
        Assert.DoesNotContain("999", explanation.Summary, StringComparison.Ordinal);
    }

    private static ProductFitService CreateService(ProductDetail product, string? content) =>
        new(
            new StubCatalog(product),
            new StubAi(content),
            NullLogger<ProductFitService>.Instance);

    private static ProductFitEvaluateRequest Answers(params (string Id, string Value)[] answers) =>
        new(answers.Select(answer => new ProductFitAnswer(answer.Id, answer.Value)).ToList());

    private static ProductDetail Laptop() => new(
        LaptopId,
        "Test 14-inch laptop",
        "Test Brand",
        "TEST-14",
        "laptops",
        "Laptops",
        "A test laptop.",
        1129.99m,
        "GBP",
        [
            Spec("ram_gb", "Memory (RAM)", "16", "GB"),
            Spec("storage_gb", "Storage", "512", "GB"),
            Spec("screen_inches", "Screen size", "14", "in")
        ],
        [
            Fact("Weight (Inc. Battery)", "1.6 kg")
        ],
        [],
        [],
        new ReviewSummary(0, null),
        []);

    private static ProductDetail Headphone() => new(
        HeadphoneId,
        "Test in-ear headphones",
        "Test Brand",
        "TEST-HP",
        "headphones",
        "Headphones",
        "A test headphone.",
        9.98m,
        "GBP",
        [],
        [],
        [],
        [],
        new ReviewSummary(0, null),
        []);

    private static SpecValue Spec(string code, string name, string value, string unit) =>
        new(code, name, value, unit, "Verified", "High", false);

    private static FactProvenance Fact(string name, string value) => new(
        Guid.NewGuid(),
        name,
        name,
        value,
        "Retailer",
        "Verified",
        "High",
        "Recorded in a test fixture",
        "Test fixture",
        false,
        true,
        [],
        []);

    private sealed class StubCatalog(ProductDetail product) : ICatalogService
    {
        public Task<ProductDetail?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ProductDetail?>(productId == product.ProductId ? product : null);

        public Task<IReadOnlyList<CategorySummary>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<FacetDefinition>> GetFacetsAsync(string categoryCode, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<FacetDefinition>> GetFacetsAsync(
            string categoryCode,
            StructuredRequirements? filters,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CategoryFilterMetadata> GetFilterMetadataAsync(
            string categoryCode,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CategoryFilterMetadata> GetFilterMetadataAsync(
            string categoryCode,
            StructuredRequirements? filters,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ValidationResult> ValidateFiltersAsync(
            StructuredRequirements requirements,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ValidationResult.Success);

        public Task<PagedResult<RankedProduct>> QueryAsync(
            ProductQuery query,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ProductTruth?> GetTruthAsync(Guid productId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubAi(string? content) : IAiInterpretationService
    {
        public string ProviderName => "stub-provider";

        public string ModelName => "stub-model";

        public bool IsConfigured => true;

        public Task<string?> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default,
            int? maxTokens = null,
            double? temperature = null) =>
            Task.FromResult(content);
    }
}
