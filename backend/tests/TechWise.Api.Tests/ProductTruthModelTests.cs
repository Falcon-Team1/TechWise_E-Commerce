using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechWise.Application.Search;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Search;

namespace TechWise.Api.Tests;

/// <summary>
/// Guards the generalized product-truth model: a definition declares its value/facet semantics, a
/// fact carries a normalized matching key without losing its recorded value, and a category declares
/// whether a question applies at all.
/// </summary>
public sealed class ProductTruthModelUnitTests
{
    [Theory]
    [InlineData("  Wired   Headphones  ", "wired headphones")]
    [InlineData("TRUE", "true")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Normalizer_produces_a_stable_matching_key(string? input, string? expected)
    {
        Assert.Equal(expected, AttributeValueNormalizer.NormalizeText(input));
    }

    [Fact]
    public void Normalizer_keeps_boolean_and_text_in_the_same_key_space()
    {
        Assert.Equal("true", AttributeValueNormalizer.NormalizeBoolean(true));
        Assert.Equal("false", AttributeValueNormalizer.NormalizeBoolean(false));
        Assert.Null(AttributeValueNormalizer.NormalizeBoolean(null));
        Assert.Equal("true", AttributeValueNormalizer.ForFact(" TRUE ", null));
    }

    [Theory]
    [InlineData("number", true, AttributeFacetTypeCodes.Range)]
    [InlineData("boolean", true, AttributeFacetTypeCodes.Toggle)]
    [InlineData("enum", true, AttributeFacetTypeCodes.MultiSelect)]
    [InlineData("text", true, AttributeFacetTypeCodes.MultiSelect)]
    [InlineData("number", false, AttributeFacetTypeCodes.None)]
    [InlineData("unknown", false, AttributeFacetTypeCodes.None)]
    public void Facet_type_is_derived_from_declared_value_type(
        string valueType,
        bool filterable,
        string expected)
    {
        Assert.Equal(expected, AttributeFacetTypeCodes.FromValueType(valueType, filterable));
    }

    [Fact]
    public void Capabilities_are_declared_per_category_not_inferred_from_facts()
    {
        Assert.True(CategoryCapabilityDefaults.SupportsCompatibility("laptops"));
        Assert.False(CategoryCapabilityDefaults.SupportsCompatibility("beauty"));
        Assert.True(CategoryCapabilityDefaults.SupportsExpiryOrShelfLife("beauty"));
        Assert.False(CategoryCapabilityDefaults.SupportsExpiryOrShelfLife("laptops"));
        Assert.False(CategoryCapabilityDefaults.SupportsEditionOrFormat("laptops"));
    }

    [Fact]
    public void Strict_validation_accepts_only_known_filterable_allowed_values()
    {
        var schema = HeadphoneSchema();

        var valid = AiSearchIntentValidator.Validate(
            Intent(new AiSearchCriterion("Type", "equals", "wired", null, null, 1, "wired")),
            schema,
            strict: true);

        Assert.NotNull(valid);
        var criterion = Assert.Single(valid!.HardFilters);
        Assert.Equal("type", criterion.Field);
        Assert.Equal("Wired", criterion.TextValue);
        Assert.Equal("equals", criterion.Operator);
    }

    [Fact]
    public void Strict_validation_rejects_a_field_the_category_does_not_have()
    {
        var schema = HeadphoneSchema();

        var result = AiSearchIntentValidator.Validate(
            Intent(new AiSearchCriterion("gpu_tier", "gte", null, 3, null, 1, "gpu")),
            schema,
            strict: true);

        Assert.Null(result);
    }

    [Fact]
    public void Strict_validation_rejects_a_value_outside_the_allowed_set()
    {
        var schema = HeadphoneSchema();

        var result = AiSearchIntentValidator.Validate(
            Intent(new AiSearchCriterion("Type", "equals", "purple", null, null, 1, "colour")),
            schema,
            strict: true);

        Assert.Null(result);
    }

    [Fact]
    public void Strict_validation_rejects_a_non_filterable_field()
    {
        var schema = HeadphoneSchema();

        var result = AiSearchIntentValidator.Validate(
            Intent(new AiSearchCriterion("Internal note", "contains", "demo", null, null, 1, "note")),
            schema,
            strict: true);

        Assert.Null(result);
    }

    [Fact]
    public void Tolerant_validation_still_drops_an_unknown_field()
    {
        var schema = HeadphoneSchema();

        var result = AiSearchIntentValidator.Validate(
            Intent(new AiSearchCriterion("gpu_tier", "gte", null, 3, null, 1, "gpu")),
            schema);

        Assert.NotNull(result);
        Assert.Empty(result!.HardFilters);
    }

    private static AiSearchIntent Intent(params AiSearchCriterion[] filters) => new(
        "headphones",
        null,
        null,
        null,
        filters,
        [],
        [],
        "Headphones.",
        0.9,
        "fake");

    private static CatalogueSchema HeadphoneSchema() => new(
        [
            new CatalogueCategory(
                "headphones",
                "Headphones",
                8,
                [
                    new CatalogueField(
                        "Type",
                        "type",
                        "text",
                        null,
                        null,
                        ["Wired", "Wireless"],
                        ["Wired", "Wireless"],
                        ["Wired", "Wireless"],
                        AttributeFacetTypeCodes.MultiSelect,
                        true),
                    new CatalogueField(
                        "Battery life",
                        "battery_hours",
                        "number",
                        "h",
                        "20-60",
                        [],
                        [],
                        null,
                        AttributeFacetTypeCodes.Range,
                        true),
                    new CatalogueField(
                        "Active noise cancelling",
                        "noise_cancelling",
                        "boolean",
                        null,
                        null,
                        ["true", "false"],
                        ["true", "false"],
                        ["true", "false"],
                        AttributeFacetTypeCodes.Toggle,
                        true),
                    new CatalogueField(
                        "Internal note",
                        "internal_note",
                        "text",
                        null,
                        null,
                        ["demo"],
                        ["demo"],
                        null,
                        AttributeFacetTypeCodes.None,
                        false)
                ])
        ],
        ["Acme"]);
}

/// <summary>Exercises the generalized model against the real migrated SQL Server schema.</summary>
[Collection("sqlserver")]
public sealed class ProductTruthModelDatabaseTests(SqlServerFixture fixture)
{
    [Fact]
    public async Task Seeded_categories_declare_capabilities_and_non_electronics_opt_out()
    {
        var context = await fixture.CreateContextAsync();

        var laptops = await context.Categories.AsNoTracking()
            .SingleAsync(category => category.CategoryCode == "laptops");
        var beauty = await context.Categories.AsNoTracking()
            .SingleAsync(category => category.CategoryCode == "beauty");

        Assert.True(laptops.SupportsCompatibility);
        Assert.True(laptops.SupportsConditionGrading);
        Assert.True(laptops.SupportsSerialEvidence);
        Assert.False(laptops.SupportsExpiryOrShelfLife);

        Assert.False(beauty.SupportsCompatibility);
        Assert.False(beauty.SupportsSerialEvidence);
        Assert.True(beauty.SupportsExpiryOrShelfLife);
    }

    [Fact]
    public async Task Compatibility_between_non_electronics_is_not_applicable_not_unknown()
    {
        var context = await fixture.CreateContextAsync();
        var beautyProductIds = await context.Products.AsNoTracking()
            .Where(product => product.Category!.CategoryCode == "beauty")
            .Select(product => product.ProductId)
            .Take(2)
            .ToListAsync();

        Assert.Equal(2, beautyProductIds.Count);

        var response = await fixture.Client.GetAsync(
            $"/api/v1/compatibility?subjectProductId={beautyProductIds[0]}&targetProductId={beautyProductIds[1]}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal("NotApplicable", root.GetProperty("outcome").GetString());
        Assert.True(root.GetProperty("isNotApplicable").GetBoolean());
        Assert.False(root.GetProperty("isUnknown").GetBoolean());
        Assert.Equal(0, root.GetProperty("conditions").GetArrayLength());
    }

    [Fact]
    public async Task Applied_definitions_expose_facet_type_and_allowed_values()
    {
        var context = await fixture.CreateContextAsync();
        var schema = await CatalogueSchemaBuilder.BuildAsync(context);

        var clothing = Assert.Single(schema.Categories, category => category.Code == "clothing");
        var size = Assert.Single(clothing.Fields, field => field.AttributeCode == "size");

        Assert.Equal(AttributeFacetTypeCodes.MultiSelect, size.FacetType);
        Assert.True(size.IsFilterable);
        Assert.NotNull(size.AllowedValues);
        Assert.Contains("L", size.AllowedValues!);
        Assert.Contains("S", size.AllowedValues!);

        var headphones = Assert.Single(schema.Categories, category => category.Code == "headphones");
        var noise = Assert.Single(headphones.Fields, field => field.AttributeCode == "noise_cancelling");

        Assert.Equal("boolean", noise.Kind);
    }

    [Fact]
    public async Task Facets_use_the_declared_presentation_type()
    {
        var response = await fixture.Client.GetAsync("/api/v1/catalog/facets?category=headphones");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var facets = document.RootElement.EnumerateArray().ToList();

        var noise = Assert.Single(
            facets,
            facet => facet.GetProperty("attributeCode").GetString() == "noise_cancelling");

        Assert.Equal("boolean", noise.GetProperty("kind").GetString());
        Assert.Equal(AttributeFacetTypeCodes.Toggle, noise.GetProperty("facetType").GetString());
        Assert.True(noise.GetProperty("isFilterable").GetBoolean());
    }

    [Fact]
    public async Task Every_text_fact_has_a_normalized_matching_key_without_losing_its_value()
    {
        var context = await fixture.CreateContextAsync();

        var anomalies = await context.ProductFacts.AsNoTracking()
            .Where(fact => !fact.IsSuperseded && fact.TextValue != null && fact.NormalizedValue == null)
            .Select(fact => fact.FactName)
            .ToListAsync();

        Assert.Empty(anomalies);

        var sample = await context.ProductFacts.AsNoTracking()
            .Where(fact => !fact.IsSuperseded && fact.TextValue != null && fact.NormalizedValue != null)
            .Select(fact => new { fact.TextValue, fact.NormalizedValue })
            .FirstAsync();

        Assert.Equal(AttributeValueNormalizer.NormalizeText(sample.TextValue), sample.NormalizedValue);
    }

    [Fact]
    public async Task Category_capabilities_are_exposed_by_the_categories_endpoint()
    {
        var response = await fixture.Client.GetAsync("/api/v1/catalog/categories");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var categories = document.RootElement.EnumerateArray().ToList();

        var laptops = Assert.Single(
            categories,
            category => category.GetProperty("categoryCode").GetString() == "laptops");
        var beauty = Assert.Single(
            categories,
            category => category.GetProperty("categoryCode").GetString() == "beauty");

        Assert.True(laptops.GetProperty("capabilities").GetProperty("supportsCompatibility").GetBoolean());
        Assert.False(beauty.GetProperty("capabilities").GetProperty("supportsCompatibility").GetBoolean());
    }
}
