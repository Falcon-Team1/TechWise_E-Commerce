using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TechWise.Application.Catalog;
using TechWise.Application.Search;
using TechWise.Infrastructure.Persistence;
using TechWise.Infrastructure.Search;

namespace TechWise.Api.Tests;

/// <summary>
/// Phase 5: AI interpretation is fed by a schema for every declared category (including categories
/// with no products), strict validation is the default for an AI plan, and every accepted plan is
/// executed by the same typed catalogue query as the deterministic parser. A failed plan is reported
/// honestly instead of being presented as AI-interpreted results.
/// </summary>
[Collection("sqlserver")]
public sealed class Phase5AiSearchTests(SqlServerFixture fixture)
{
    private sealed class FakeInterpreter(
        Func<string, CatalogueSchema, AiSearchIntent?> interpret,
        bool configured = true) : IAiSearchInterpreter
    {
        public bool IsConfigured => configured;

        public string ProviderName => "fake-provider";

        public string ModelName => "fake-model";

        public Task<AiSearchIntent?> InterpretAsync(
            string text,
            CatalogueSchema schema,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(interpret(text, schema));
    }

    private static AiSearchIntent Intent(
        string? category,
        IReadOnlyList<AiSearchCriterion>? filters = null,
        IReadOnlyList<AiSearchCriterion>? preferences = null,
        IReadOnlyList<string>? keywords = null) =>
        new(
            category,
            Brand: null,
            MinPrice: null,
            MaxPrice: null,
            HardFilters: filters ?? [],
            SoftPreferences: preferences ?? [],
            Keywords: keywords ?? [],
            Summary: "Test plan.",
            Confidence: 0.9,
            ProviderLabel: "fake");

    private static AiSearchCriterion Criterion(
        string field,
        string op,
        string? text = null,
        decimal? value = null,
        decimal? max = null) =>
        new(field, op, text, value, max, 1, "test");

    private static AiCatalogueSearchService Service(
        TechWiseDbContext db,
        ICatalogService catalog,
        IAiSearchInterpreter interpreter) =>
        new(db, catalog, interpreter, NullLogger<AiCatalogueSearchService>.Instance);

    [Fact]
    public async Task Schema_includes_all_declared_categories_including_empty_ones()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();

        var schema = await CatalogueSchemaBuilder.BuildAsync(db);

        var declared = new[]
        {
            "laptops", "smartphones", "headphones", "monitors", "washing_machines", "clothing",
            "tablets", "furniture", "beauty", "books", "home_kitchen", "sports_outdoor"
        };

        // The seeder declares exactly these twelve categories. Marketplace tests may add TEST-ONLY
        // category rows to the shared test database, so assert the declared set is present rather
        // than pinning an exact global count.
        Assert.All(declared, code => Assert.Contains(schema.Categories, category => category.Code == code));
        Assert.True(schema.Categories.Count >= declared.Length);

        var books = Assert.Single(schema.Categories, category => category.Code == "books");
        Assert.Equal(0, books.ProductCount);
        Assert.Contains("book", books.Aliases ?? []);
        var genre = Assert.Single(books.Fields, field => field.AttributeCode == "genre");
        Assert.Equal("enum", genre.Kind);
        Assert.Contains("Fiction", genre.AllowedValues ?? []);

        var beauty = Assert.Single(schema.Categories, category => category.Code == "beauty");
        Assert.Contains("expiry-or-shelf-life", beauty.Capabilities ?? []);

        var laptops = Assert.Single(schema.Categories, category => category.Code == "laptops");
        Assert.True(laptops.ProductCount > 0);
        Assert.Contains("compatibility", laptops.Capabilities ?? []);
        Assert.NotEmpty(laptops.Currencies ?? []);

        // A declared field with no recorded facts is still in the schema, so an empty category can
        // render and be interpreted from its schema rather than fabricated.
        var pages = Assert.Single(books.Fields, field => field.AttributeCode == "pages");
        Assert.Equal("number", pages.Kind);
        Assert.Equal("pages", pages.AttributeCode);
    }

    [Fact]
    public async Task Strict_validation_rejects_an_unknown_field_that_tolerant_mode_drops()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var schema = await CatalogueSchemaBuilder.BuildAsync(db);

        var intent = Intent(
            "laptops",
            [Criterion("warp_drive", "contains", "warp 9")]);

        Assert.Null(AiSearchIntentValidator.ValidateStrict(intent, schema));

        var tolerant = AiSearchIntentValidator.Validate(intent, schema);
        Assert.NotNull(tolerant);
        Assert.Empty(tolerant!.HardFilters);
    }

    [Fact]
    public async Task Strict_validation_rejects_an_undeclared_enum_value()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var schema = await CatalogueSchemaBuilder.BuildAsync(db);

        var invented = Intent(
            "books",
            [Criterion("genre", "in", "Poetry")]);

        Assert.Null(AiSearchIntentValidator.ValidateStrict(invented, schema));

        var allowed = Intent(
            "books",
            [Criterion("genre", "in", "Fiction")]);
        var validated = AiSearchIntentValidator.ValidateStrict(allowed, schema);

        Assert.NotNull(validated);
        var filter = Assert.Single(validated!.HardFilters);
        Assert.Equal("genre", filter.Field);
        Assert.Equal("equals", filter.Operator);
        Assert.Equal("Fiction", filter.TextValue);
    }

    [Fact]
    public async Task Ai_plan_executes_through_the_same_typed_filter_path_as_a_direct_query()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        var schema = await CatalogueSchemaBuilder.BuildAsync(db);

        var intent = Intent(
            "laptops",
            [Criterion("ram_gb", "gte", value: 16)]);

        var applied = AiSearchIntentValidator.ValidateStrict(intent, schema);
        Assert.NotNull(applied);

        var service = Service(db, catalog, new FakeInterpreter((_, _) => intent));
        var attempt = await service.TrySearchAsync(new SearchRequest("laptop with at least 16 GB RAM"));

        Assert.NotNull(attempt.Response);
        Assert.Null(attempt.FallbackReason);
        Assert.Equal(AiSearchExecutors.AiGrounded, attempt.Response!.ExecutedBy);

        var requirements = attempt.Response.Interpretation.Requirements;
        var constraint = Assert.Single(requirements.AttributeConstraints);
        Assert.Equal("ram_gb", constraint.AttributeCode);
        Assert.Equal(16, constraint.MinValue);
        Assert.True(requirements.FactConstraints.Count == 0);

        var direct = await catalog.QueryAsync(
            new ProductQuery(requirements, "relevance", 1, 20));

        Assert.True(direct.Total > 0);
        Assert.Equal(direct.Total, attempt.Response.Results.Total);
    }

    [Fact]
    public async Task Book_category_is_honestly_empty_and_beauty_uses_the_same_typed_filter()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();

        var book = Intent("books", [Criterion("genre", "in", "Fiction")]);
        var bookAttempt = await Service(db, catalog, new FakeInterpreter((_, _) => book))
            .TrySearchAsync(new SearchRequest("a fiction book"));

        Assert.NotNull(bookAttempt.Response);
        Assert.Equal(0, bookAttempt.Response!.Results.Total);
        Assert.True(bookAttempt.Response.Interpretation.MatchesNothing);
        var bookConstraint = Assert.Single(bookAttempt.Response.Interpretation.Requirements.AttributeConstraints);
        Assert.Equal("genre", bookConstraint.AttributeCode);
        Assert.Equal("Fiction", bookConstraint.TextValue);
        Assert.Equal("eq", bookConstraint.Operator);

        var beauty = Intent("beauty", [Criterion("skin_type", "in", "Dry")]);
        var beautyAttempt = await Service(db, catalog, new FakeInterpreter((_, _) => beauty))
            .TrySearchAsync(new SearchRequest("a moisturiser for dry skin"));

        Assert.NotNull(beautyAttempt.Response);
        Assert.Contains(
            beautyAttempt.Response!.Interpretation.Requirements.AttributeConstraints,
            constraint => constraint.AttributeCode == "skin_type" && constraint.TextValue == "Dry");
        var direct = await catalog.QueryAsync(
            new ProductQuery(beautyAttempt.Response.Interpretation.Requirements, "relevance", 1, 20));
        Assert.Equal(direct.Total, beautyAttempt.Response.Results.Total);
        Assert.True(direct.Total > 0);
        Assert.False(beautyAttempt.Response.Interpretation.MatchesNothing);
    }

    [Fact]
    public async Task No_provider_key_falls_back_to_the_deterministic_parser_with_a_reason()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();

        var ai = Service(db, catalog, new FakeInterpreter((_, _) => null, configured: false));
        var search = new SearchService(db, catalog, ai, NullLogger<SearchService>.Instance);

        var response = await search.SearchAsync(new SearchRequest("laptop with 16GB RAM"));

        Assert.Equal(AiSearchExecutors.Deterministic, response.ExecutedBy);
        Assert.Equal(AiSearchAttempt.Reasons.NotConfigured, response.FallbackReason);
        Assert.NotNull(response.Interpretation.Requirements.CategoryCode);
    }

    [Fact]
    public async Task Malformed_provider_reply_falls_back_with_its_own_reason()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();

        var attempt = await Service(db, catalog, new FakeInterpreter((_, _) => null))
            .TrySearchAsync(new SearchRequest("a laptop"));

        Assert.Null(attempt.Response);
        Assert.Equal(AiSearchAttempt.Reasons.MalformedResponse, attempt.FallbackReason);
    }

    [Fact]
    public async Task Provider_timeout_falls_back_without_breaking_search()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();

        var attempt = await Service(
                db,
                catalog,
                new FakeInterpreter((_, _) => throw new TimeoutException()))
            .TrySearchAsync(new SearchRequest("a laptop"));

        Assert.Null(attempt.Response);
        Assert.Equal(AiSearchAttempt.Reasons.Timeout, attempt.FallbackReason);
    }

    [Fact]
    public async Task Validator_rejection_and_keywords_only_plans_fall_back_honestly()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();

        var rejected = Intent(
            "laptops",
            [Criterion("warp_drive", "contains", "warp 9")]);
        var rejectedAttempt = await Service(db, catalog, new FakeInterpreter((_, _) => rejected))
            .TrySearchAsync(new SearchRequest("a laptop"));

        Assert.Null(rejectedAttempt.Response);
        Assert.Equal(AiSearchAttempt.Reasons.ValidatorRejected, rejectedAttempt.FallbackReason);

        var keywordsOnly = Intent(null, keywords: ["quiet", "family"]);
        var keywordsAttempt = await Service(db, catalog, new FakeInterpreter((_, _) => keywordsOnly))
            .TrySearchAsync(new SearchRequest("something quiet for the family"));

        Assert.Null(keywordsAttempt.Response);
        Assert.Equal(AiSearchAttempt.Reasons.NoStructuralSignal, keywordsAttempt.FallbackReason);
    }

    [Fact]
    public async Task Refined_search_reuses_typed_requirements_without_reinterpreting_prose()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();

        var ai = Service(db, catalog, new FakeInterpreter((_, _) => null, configured: false));
        var search = new SearchService(db, catalog, ai, NullLogger<SearchService>.Instance);

        var requirements = new StructuredRequirements
        {
            CategoryCode = "laptops",
            AttributeConstraints =
            [
                new AttributeConstraint("ram_gb", 16, null, null, IsInferred: false)
            ]
        };

        var response = await search.RefineAsync(new RefineSearchRequest(requirements, AiInterpreted: true));

        Assert.Equal("ai-assisted+refined", response.ExecutedBy);
        Assert.Equal("laptops", response.Interpretation.Requirements.CategoryCode);
        Assert.True(response.Results.Total > 0);
    }
}
