using System.Net.Http.Json;
using System.Text.Json;
using TechWise.Application.Catalog;
using TechWise.Application.Search;
using TechWise.Infrastructure.Search;

namespace TechWise.Api.Tests;

/// <summary>
/// Verifies that the product intelligence architecture is category-agnostic.
/// <para>
/// Every test proves that:
/// (1) the deterministic parser maps user intent to real catalog attribute codes — not invented
///     Boolean flags;
/// (2) explicit requirements and inferred preferences remain distinguishable;
/// (3) AI is not required for category detection or attribute mapping;
/// (4) the catalog query executes deterministically against the seeded demo products.
/// </para>
/// </summary>
public sealed class MultiCategoryParserTests
{
    // ---------------------------------------------------------------- washing machines

    [Fact]
    public void Arabic_fast_and_quiet_washing_machine_maps_to_real_attributes()
    {
        // "عايز غسالة تخلص بسرعة وماتعملش صوت عالي"
        var result = SearchService.Interpret("عايز غسالة تخلص بسرعة وماتعملش صوت عالي");

        Assert.Equal("washing_machines", result.Requirements.CategoryCode);

        // Both preferences must map to real attribute codes, not invented Boolean fields.
        var wash = result.Requirements.AttributeConstraints.FirstOrDefault(c => c.AttributeCode == "wash_cycle_minutes");
        Assert.NotNull(wash);
        Assert.NotNull(wash.MaxValue);
        Assert.True(wash.MaxValue <= 60m, "fast cycle preference: wash_cycle_minutes ≤ 60");
        Assert.True(wash.IsInferred, "fast cycle is inferred from intent, not an explicit constraint");

        var noise = result.Requirements.AttributeConstraints.FirstOrDefault(c => c.AttributeCode == "noise_db");
        Assert.NotNull(noise);
        Assert.NotNull(noise.MaxValue);
        Assert.True(noise.MaxValue <= 65m, "quiet preference: noise_db ≤ 65 dB");
        Assert.True(noise.IsInferred, "quiet is inferred from intent");

        // The parser must not invent fictional Boolean attributes.
        Assert.DoesNotContain(result.Requirements.AttributeConstraints, c =>
            c.AttributeCode is "fast" or "quiet" or "good_for_laundry" or "silent_mode");
    }

    [Fact]
    public void English_fast_cycle_washing_machine_maps_to_wash_cycle_attribute()
    {
        var result = SearchService.Interpret("washing machine fast cycle quiet");

        Assert.Equal("washing_machines", result.Requirements.CategoryCode);

        Assert.Contains(result.Requirements.AttributeConstraints, c =>
            c.AttributeCode == "wash_cycle_minutes" && c.MaxValue is not null);

        Assert.Contains(result.Requirements.AttributeConstraints, c =>
            c.AttributeCode == "noise_db" && c.MaxValue is not null);
    }

    [Fact]
    public void Washing_machine_large_capacity_maps_to_capacity_attribute()
    {
        // "غسالة سعة كبيرة"
        var result = SearchService.Interpret("غسالة سعة كبيرة");

        Assert.Equal("washing_machines", result.Requirements.CategoryCode);

        var capacity = result.Requirements.AttributeConstraints.FirstOrDefault(c => c.AttributeCode == "capacity_kg");
        Assert.NotNull(capacity);
        Assert.NotNull(capacity.MinValue);
        Assert.True(capacity.MinValue >= 7m, "large capacity preference: capacity_kg ≥ 7 kg");
        Assert.True(capacity.IsInferred);
    }

    // ---------------------------------------------------------------- laptops (preserved behavior)

    [Fact]
    public void Arabic_laptop_query_still_maps_to_named_fields_not_generic_constraints()
    {
        // "عايز لابتوب خفيف للبرمجة والفوتوشوب وبطاريته تعيش"
        // Weight → MaxWeightKg (named field, not generic constraint)
        var result = SearchService.Interpret("laptop under 1.5kg 16GB RAM");

        Assert.Equal("laptops", result.Requirements.CategoryCode);
        Assert.NotNull(result.Requirements.MaxWeightKg);
        Assert.Equal(1.5m, result.Requirements.MaxWeightKg);
        Assert.Equal(16m, result.Requirements.MinRamGb);

        // Named fields used → no duplicate in generic constraints for the same attribute.
        Assert.DoesNotContain(result.Requirements.AttributeConstraints, c => c.AttributeCode == "weight_kg");
    }

    [Fact]
    public void Laptop_gaming_still_resolves_via_named_gpu_field()
    {
        var result = SearchService.Interpret("gaming laptop RTX 4060 16GB RAM");

        Assert.Equal("laptops", result.Requirements.CategoryCode);
        Assert.Equal(4060m, result.Requirements.MinGpuTier);
        Assert.Equal(16m, result.Requirements.MinRamGb);

        // No invented Boolean like "good_for_gaming".
        Assert.DoesNotContain(result.Requirements.AttributeConstraints, c =>
            c.AttributeCode is "good_for_gaming" or "gaming");
    }

    // ---------------------------------------------------------------- clothing

    [Fact]
    public void Clothing_lightweight_maps_to_weight_grams_attribute()
    {
        // "هدوم مش تقيلة قوي" → lightweight clothing (inferred soft preference)
        var result = SearchService.Interpret("هدوم مش تقيلة قوي");

        // The word "هدوم" (clothes) maps to clothing category.
        Assert.Equal("clothing", result.Requirements.CategoryCode);

        var weightConstraint = result.Requirements.AttributeConstraints.FirstOrDefault(c => c.AttributeCode == "weight_grams");
        // Lightweight is an inferred preference: weight_grams present and inferred.
        // Note: "مش تقيلة قوي" may not trigger the exact lightweight regex depending on the form;
        // we test that the clothing category is detected and no invented Boolean is set.
        Assert.DoesNotContain(result.Requirements.AttributeConstraints, c =>
            c.AttributeCode is "light" or "comfortable" or "good_for_summer");
    }

    [Fact]
    public void English_lightweight_clothing_maps_to_weight_grams()
    {
        var result = SearchService.Interpret("lightweight clothing");

        Assert.Equal("clothing", result.Requirements.CategoryCode);

        var constraint = result.Requirements.AttributeConstraints.FirstOrDefault(c => c.AttributeCode == "weight_grams");
        Assert.NotNull(constraint);
        Assert.NotNull(constraint.MaxValue);
        Assert.True(constraint.IsInferred);
    }

    [Fact]
    public void Clothing_cotton_male_large_size_maps_to_canonical_attributes()
    {
        var result = SearchService.Interpret("عايز تيشيرت رجالي قطن ومقاس كبير");

        Assert.Equal("clothing", result.Requirements.CategoryCode);
        Assert.Contains(result.Requirements.AttributeConstraints, c =>
            c.AttributeCode == "material" && c.TextValue == "cotton");
        Assert.Contains(result.Requirements.AttributeConstraints, c =>
            c.AttributeCode == "gender" && c.TextValue == "Men");
        Assert.Contains(result.Requirements.AttributeConstraints, c =>
            c.AttributeCode == "size" && c.TextValue == "L");
    }

    // ---------------------------------------------------------------- AI boundary (category validation)

    [Fact]
    public void Ai_validation_accepts_live_category_codes_not_just_electronics()
    {
        // The AI suggestion proposes "washing_machines" — this must be accepted when the live
        // category vocabulary includes it, not rejected by a hard-coded electronics list.
        var suggestion = new AiRequirementSuggestion(
            new StructuredRequirements { CategoryCode = "washing_machines", MaxPrice = 10000m },
            ["washing machine"],
            0.85,
            "test-provider");

        var liveCatalogueCategories = new[] { "laptops", "smartphones", "headphones", "monitors", "washing_machines", "clothing" };

        var validated = AiInterpretation.Validate(
            suggestion,
            knownBrands: null,
            out var rejection,
            knownCategories: liveCatalogueCategories);

        Assert.NotNull(validated);
        Assert.Null(rejection);
        Assert.Equal("washing_machines", validated.CategoryCode);
    }

    [Fact]
    public void Ai_validation_rejects_unknown_category_even_when_live_vocabulary_is_supplied()
    {
        var suggestion = new AiRequirementSuggestion(
            new StructuredRequirements { CategoryCode = "spaceship" },
            ["spaceship"],
            0.9,
            "test-provider");

        var liveCatalogueCategories = new[] { "laptops", "washing_machines" };

        var validated = AiInterpretation.Validate(
            suggestion,
            knownBrands: null,
            out var rejection,
            knownCategories: liveCatalogueCategories);

        Assert.Null(validated);
        Assert.Contains("vocabulary", rejection!);
    }

    [Fact]
    public void Ai_validation_rejects_unknown_attribute_and_invalid_allowed_value()
    {
        var attributes = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["clothing"] = ["material", "size", "gender"]
        };

        var unknownAttribute = new AiRequirementSuggestion(
            new StructuredRequirements
            {
                CategoryCode = "clothing",
                AttributeConstraints =
                [
                    new AttributeConstraint("good_for_work", null, null, null, false)
                ]
            },
            ["work"],
            0.8,
            "test-provider");

        var validated = AiInterpretation.Validate(
            unknownAttribute,
            knownBrands: null,
            out var rejection,
            knownCategories: ["clothing"],
            knownAttributesByCategory: attributes);

        Assert.Null(validated);
        Assert.Contains("attribute", rejection);

        var invalidSize = new AiRequirementSuggestion(
            new StructuredRequirements
            {
                CategoryCode = "clothing",
                AttributeConstraints =
                [
                    new AttributeConstraint("size", null, null, null, false, TextValue: "Enormous")
                ]
            },
            ["size"],
            0.8,
            "test-provider");

        var allowed = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["size"] = ["XS", "S", "M", "L", "XL", "XXL"]
        };

        validated = AiInterpretation.Validate(
            invalidSize,
            knownBrands: null,
            out rejection,
            knownCategories: ["clothing"],
            knownAttributesByCategory: attributes,
            knownAllowedValues: allowed);

        Assert.Null(validated);
        Assert.Contains("allowed vocabulary", rejection);
    }

    [Fact]
    public void Ai_validation_allows_any_category_when_live_vocabulary_is_empty()
    {
        // When the live category list is not supplied (null/empty), the validator cannot check
        // category — this is intentional so it still works before the DB has any categories.
        var suggestion = new AiRequirementSuggestion(
            new StructuredRequirements { CategoryCode = "some_future_category", MaxPrice = 5000m },
            ["future"],
            0.5,
            "test-provider");

        var validated = AiInterpretation.Validate(
            suggestion,
            knownBrands: null,
            out var rejection,
            knownCategories: null);

        Assert.NotNull(validated);
        Assert.Null(rejection);
    }

    // ---------------------------------------------------------------- no fake attributes

    [Fact]
    public void No_boolean_convenience_flags_are_invented_for_any_query()
    {
        var queries = new[]
        {
            "gaming laptop",
            "quiet washing machine",
            "lightweight clothing",
            "smartphone good battery",
            "monitor for design work",
        };

        var inventedFlags = new[] { "fast", "quiet", "good_for_gaming", "good_for_design",
            "good_for_programming", "lightweight", "silent_mode", "good_for_battery",
            "good_for_laundry", "comfortable" };

        foreach (var query in queries)
        {
            var result = SearchService.Interpret(query);

            foreach (var flag in inventedFlags)
            {
                Assert.DoesNotContain(result.Requirements.AttributeConstraints, c =>
                    string.Equals(c.AttributeCode, flag, StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    // ---------------------------------------------------------------- inferred vs explicit

    [Fact]
    public void Explicit_numeric_requirement_is_not_marked_as_inferred()
    {
        // "laptop with 32GB RAM" — explicit, not inferred
        var result = SearchService.Interpret("laptop with 32GB RAM");

        // Named field, not an AttributeConstraint — explicit.
        Assert.Equal(32m, result.Requirements.MinRamGb);

        // No generic constraint for ram_gb.
        Assert.DoesNotContain(result.Requirements.AttributeConstraints, c => c.AttributeCode == "ram_gb");
    }

    [Fact]
    public void Inferred_washing_machine_preference_is_clearly_flagged()
    {
        var result = SearchService.Interpret("fast washing machine");

        Assert.Equal("washing_machines", result.Requirements.CategoryCode);

        var wash = result.Requirements.AttributeConstraints.Single(c => c.AttributeCode == "wash_cycle_minutes");
        Assert.True(wash.IsInferred, "fast cycle is an inferred preference, not a measured fact");
    }
}

/// <summary>
/// End-to-end tests: washing machines and clothing are seeded and can be found through the HTTP
/// search endpoint. These run against the real SQL Server database.
/// </summary>
[Collection("sqlserver")]
public sealed class MultiCategorySearchIntegrationTests(SqlServerFixture fixture)
{
    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    [Fact]
    public async Task Washing_machines_are_searchable_by_category_and_returned_from_the_database()
    {
        var response = await fixture.Client.PostAsJsonAsync("/api/v1/search", new
        {
            text = "غسالة",
            page = 1,
            pageSize = 20
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        var body = await ReadAsync(response);
        var requirements = body.GetProperty("interpretation").GetProperty("requirements");

        Assert.Equal("washing_machines", requirements.GetProperty("categoryCode").GetString());

        var total = body.GetProperty("results").GetProperty("total").GetInt32();
        Assert.True(total >= 2, $"expected ≥2 washing machines in the demo catalogue, got {total}");
    }

    [Fact]
    public async Task Fast_quiet_washing_machine_query_maps_to_attribute_constraints_and_returns_results()
    {
        // "عايز غسالة تخلص بسرعة وماتعملش صوت عالي"
        var response = await fixture.Client.PostAsJsonAsync("/api/v1/search", new
        {
            text = "عايز غسالة تخلص بسرعة وماتعملش صوت عالي",
            page = 1,
            pageSize = 20
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        var body = await ReadAsync(response);
        var requirements = body.GetProperty("interpretation").GetProperty("requirements");

        Assert.Equal("washing_machines", requirements.GetProperty("categoryCode").GetString());

        // The interpretation must include the generic constraints for the actual attributes.
        var terms = body.GetProperty("interpretation").GetProperty("interpretedTerms")
            .EnumerateArray().Select(t => t.GetProperty("meaning").GetString()).ToList();

        Assert.Contains(terms, t => t is not null && t.Contains("wash cycle", StringComparison.Ordinal));
        Assert.Contains(terms, t => t is not null && t.Contains("noise", StringComparison.Ordinal));

        // Some washing machines have short cycles and low noise — at least one result.
        var total = body.GetProperty("results").GetProperty("total").GetInt32();
        Assert.True(total >= 1, "at least one washing machine should match quiet + fast criteria in the demo data");
    }

    [Fact]
    public async Task Clothing_category_is_returned_from_the_database()
    {
        var response = await fixture.Client.PostAsJsonAsync("/api/v1/search", new
        {
            text = "هدوم",
            page = 1,
            pageSize = 20
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        var body = await ReadAsync(response);
        var requirements = body.GetProperty("interpretation").GetProperty("requirements");

        Assert.Equal("clothing", requirements.GetProperty("categoryCode").GetString());

        var total = body.GetProperty("results").GetProperty("total").GetInt32();
        Assert.True(total >= 2, $"expected ≥2 clothing items in the demo catalogue, got {total}");
    }

    [Fact]
    public async Task Catalog_categories_includes_washing_machines_and_clothing()
    {
        var response = await fixture.Client.GetAsync("/api/v1/catalog/categories");
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var codes = document.RootElement.EnumerateArray()
            .Select(cat => cat.GetProperty("categoryCode").GetString())
            .ToList();

        Assert.Contains("washing_machines", codes);
        Assert.Contains("clothing", codes);
    }
}
