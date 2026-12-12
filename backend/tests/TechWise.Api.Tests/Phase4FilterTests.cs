using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Api.Tests;

/// <summary>
/// Phase 4: typed, schema-driven browsing filters. Facets must be declared by the category schema
/// (including empty categories), count only the products matching the other active filters, and the
/// same typed execution path must handle numeric ranges, enum IN-lists, booleans, brand, price and
/// free text without accepting an unknown field or undeclared enum value.
/// </summary>
[Collection("sqlserver")]
public sealed class Phase4FilterTests(SqlServerFixture fixture)
{
    private async Task<JsonElement> GetJsonAsync(string url)
    {
        var response = await fixture.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private static JsonElement Facet(JsonElement facets, string attributeCode) =>
        facets.EnumerateArray().Single(facet =>
            facet.GetProperty("attributeCode").GetString() == attributeCode);

    private static List<JsonElement> Items(JsonElement products) =>
        products.GetProperty("items").EnumerateArray().ToList();

    [Fact]
    public async Task Facets_for_an_empty_category_come_from_its_declared_schema()
    {
        var facets = await GetJsonAsync("/api/v1/catalog/facets?category=books");

        var pages = Facet(facets, "pages");
        Assert.Equal("number", pages.GetProperty("dataType").GetString());
        Assert.Equal("Range", pages.GetProperty("facetType").GetString());
        Assert.Equal(JsonValueKind.Null, pages.GetProperty("min").ValueKind);
        Assert.Equal(JsonValueKind.Null, pages.GetProperty("max").ValueKind);

        var genre = Facet(facets, "genre");
        Assert.Equal("enum", genre.GetProperty("dataType").GetString());
        Assert.Equal("MultiSelect", genre.GetProperty("facetType").GetString());
        var genres = genre.GetProperty("values").EnumerateArray().ToList();
        Assert.Contains(genres, value => value.GetProperty("value").GetString() == "Fiction");
        Assert.All(genres, value => Assert.Equal(0, value.GetProperty("count").GetInt32()));

        // A text attribute with no declared allowed values still exists in the schema; it simply has
        // no recorded values yet, so the panel can render a free-text control.
        var author = Facet(facets, "author");
        Assert.Equal("text", author.GetProperty("dataType").GetString());
        Assert.Equal(0, author.GetProperty("values").GetArrayLength());
    }

    [Fact]
    public async Task Boolean_facets_are_declared_even_when_the_category_has_no_products()
    {
        var facets = await GetJsonAsync("/api/v1/catalog/facets?category=beauty");

        var vegan = Facet(facets, "vegan");
        Assert.Equal("boolean", vegan.GetProperty("dataType").GetString());
        Assert.Equal("Toggle", vegan.GetProperty("facetType").GetString());
        var values = vegan.GetProperty("values").EnumerateArray().ToList();
        Assert.Contains(values, value => value.GetProperty("value").GetString() == "true");
        Assert.Contains(values, value => value.GetProperty("value").GetString() == "false");
    }

    [Fact]
    public async Task Live_electronics_facets_are_typed_and_carry_observed_counts()
    {
        var facets = await GetJsonAsync("/api/v1/catalog/facets?category=laptops");

        var ram = Facet(facets, "ram_gb");
        Assert.Equal("number", ram.GetProperty("dataType").GetString());
        Assert.Equal("Range", ram.GetProperty("facetType").GetString());
        Assert.Equal("GB", ram.GetProperty("unit").GetString());
        Assert.True(ram.GetProperty("min").GetDecimal() <= 16);
        Assert.True(ram.GetProperty("max").GetDecimal() >= 32);

        var processor = Facet(facets, "processor");
        Assert.Equal("MultiSelect", processor.GetProperty("facetType").GetString());
        var processorValues = processor.GetProperty("values").EnumerateArray().ToList();
        Assert.NotEmpty(processorValues);
        Assert.All(processorValues, value => Assert.True(value.GetProperty("count").GetInt32() > 0));

        var allProducts = await GetJsonAsync("/api/v1/catalog/products?category=laptops&page=1&pageSize=100");
        Assert.True(processorValues.Sum(value => value.GetProperty("count").GetInt32())
            >= allProducts.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Numeric_range_filter_matches_only_products_inside_the_range()
    {
        var facets = await GetJsonAsync("/api/v1/catalog/facets?category=laptops");
        var ram = Facet(facets, "ram_gb");
        var minimum = ram.GetProperty("min").GetDecimal();
        var maximum = ram.GetProperty("max").GetDecimal();

        var all = await GetJsonAsync("/api/v1/catalog/products?category=laptops&page=1&pageSize=100");
        var allTotal = all.GetProperty("total").GetInt32();

        // Every product records RAM, so a floor at the observed minimum keeps all of them.
        var floor = await GetJsonAsync(
            $"/api/v1/catalog/products?category=laptops&attr=ram_gb:min:{minimum.ToString(System.Globalization.CultureInfo.InvariantCulture)}&page=1&pageSize=100");
        Assert.Equal(allTotal, floor.GetProperty("total").GetInt32());

        // A ceiling at the observed maximum keeps at least one product but not all of them.
        var ceiling = await GetJsonAsync(
            $"/api/v1/catalog/products?category=laptops&attr=ram_gb:max:{maximum.ToString(System.Globalization.CultureInfo.InvariantCulture)}&page=1&pageSize=100");
        var ceilingTotal = ceiling.GetProperty("total").GetInt32();
        Assert.InRange(ceilingTotal, 1, allTotal);

        // Nothing can be above the maximum recorded value.
        var impossible = await GetJsonAsync(
            $"/api/v1/catalog/products?category=laptops&attr=ram_gb:min:{(maximum + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)}&page=1&pageSize=100");
        Assert.Equal(0, impossible.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Multiple_values_for_one_attribute_are_an_or_list()
    {
        var facets = await GetJsonAsync("/api/v1/catalog/facets?category=laptops");
        var values = Facet(facets, "processor").GetProperty("values").EnumerateArray().ToList();
        Assert.True(values.Count >= 2);

        var first = values[0];
        var second = values[1];
        var firstValue = first.GetProperty("value").GetString()!;
        var secondValue = second.GetProperty("value").GetString()!;
        var expected = first.GetProperty("count").GetInt32() + second.GetProperty("count").GetInt32();

        var url = "/api/v1/catalog/products?category=laptops"
            + $"&attr=processor:eq:{Uri.EscapeDataString(firstValue)}"
            + $"&attr=processor:eq:{Uri.EscapeDataString(secondValue)}"
            + "&page=1&pageSize=100";

        var products = await GetJsonAsync(url);
        var total = products.GetProperty("total").GetInt32();

        // OR semantics: at least either value's matches, and never more than their sum.
        Assert.InRange(
            total,
            Math.Max(first.GetProperty("count").GetInt32(), second.GetProperty("count").GetInt32()),
            expected);
    }

    [Fact]
    public async Task Facet_counts_narrow_with_the_other_active_filters()
    {
        var before = await GetJsonAsync("/api/v1/catalog/facets?category=laptops");
        var beforeProcessor = Facet(before, "processor");
        var beforeTotal = beforeProcessor.GetProperty("values").EnumerateArray()
            .Sum(value => value.GetProperty("count").GetInt32());

        var ram = Facet(before, "ram_gb");
        var maximum = ram.GetProperty("max").GetDecimal();

        var narrowed = await GetJsonAsync(
            $"/api/v1/catalog/facets?category=laptops&attr=ram_gb:min:{maximum.ToString(System.Globalization.CultureInfo.InvariantCulture)}");

        var narrowedProcessor = Facet(narrowed, "processor");
        var narrowedTotal = narrowedProcessor.GetProperty("values").EnumerateArray()
            .Sum(value => value.GetProperty("count").GetInt32());

        Assert.True(beforeTotal > 0);
        Assert.InRange(narrowedTotal, 1, beforeTotal);
        Assert.True(narrowedTotal < beforeTotal);

        // The numeric facet keeps its own full range: its own constraint is excluded from its counts.
        var narrowedRam = Facet(narrowed, "ram_gb");
        Assert.Equal(ram.GetProperty("min").GetDecimal(), narrowedRam.GetProperty("min").GetDecimal());
    }

    [Fact]
    public async Task Brand_and_numeric_filters_combine_with_and()
    {
        var ramProducts = await GetJsonAsync(
            "/api/v1/catalog/products?category=laptops&attr=ram_gb:min:24&page=1&pageSize=100");
        var brand = Items(ramProducts)[0].GetProperty("product").GetProperty("brand").GetString()!;

        var combined = await GetJsonAsync(
            $"/api/v1/catalog/products?category=laptops&brand={Uri.EscapeDataString(brand)}"
            + "&attr=ram_gb:min:24&page=1&pageSize=100");

        var items = Items(combined);
        Assert.NotEmpty(items);
        Assert.All(items, item => Assert.Equal(
            brand,
            item.GetProperty("product").GetProperty("brand").GetString()));
        Assert.All(items, item => Assert.True(
            combined.GetProperty("total").GetInt32() <= ramProducts.GetProperty("total").GetInt32()));
    }

    [Fact]
    public async Task Price_ceiling_matches_only_products_at_or_below_it()
    {
        var metadata = await GetJsonAsync("/api/v1/catalog/filter-metadata?category=laptops");
        var cheapest = metadata.GetProperty("minPrice").GetDecimal();

        var products = await GetJsonAsync(
            $"/api/v1/catalog/products?category=laptops&maxPrice={cheapest.ToString(System.Globalization.CultureInfo.InvariantCulture)}&page=1&pageSize=100");

        var items = Items(products);
        Assert.NotEmpty(items);
        Assert.All(items, item =>
        {
            var price = item.GetProperty("product").GetProperty("referencePrice");
            Assert.Equal(JsonValueKind.Number, price.ValueKind);
            Assert.True(price.GetDecimal() <= cheapest);
        });
    }

    [Fact]
    public async Task Free_text_contains_filter_is_parameterized_and_restricts_the_set()
    {
        var all = await GetJsonAsync("/api/v1/catalog/products?category=laptops&page=1&pageSize=100");
        var matches = await GetJsonAsync(
            "/api/v1/catalog/products?category=laptops&attr=processor:contains:Intel&page=1&pageSize=100");

        var total = matches.GetProperty("total").GetInt32();
        Assert.True(total > 0);
        Assert.True(total < all.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_declared_enum_value_is_accepted_for_an_empty_category_and_returns_no_products()
    {
        var products = await GetJsonAsync(
            "/api/v1/catalog/products?category=books&attr=genre:eq:Fiction&page=1&pageSize=20");

        Assert.Equal(0, products.GetProperty("total").GetInt32());
        Assert.Empty(Items(products));
    }

    [Fact]
    public async Task An_unknown_filter_field_is_rejected_before_querying()
    {
        var response = await fixture.Client.GetAsync(
            "/api/v1/catalog/products?category=laptops&attr=not_a_field:eq:x");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("validation_failed", root.GetProperty("code").GetString());
        Assert.True(root.GetProperty("errors").TryGetProperty("attr.not_a_field", out _));
    }

    [Fact]
    public async Task An_undeclared_enum_value_is_rejected_before_querying()
    {
        var response = await fixture.Client.GetAsync(
            "/api/v1/catalog/products?category=books&attr=genre:eq:NotARealGenre");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.GetProperty("errors").TryGetProperty("attr.genre", out _));
    }

    [Fact]
    public async Task Filter_metadata_reports_the_schema_facets_and_observed_price_bounds()
    {
        var metadata = await GetJsonAsync("/api/v1/catalog/filter-metadata?category=monitors");

        Assert.Equal("monitors", metadata.GetProperty("categoryCode").GetString());
        Assert.NotEmpty(metadata.GetProperty("brands").EnumerateArray());
        Assert.True(metadata.GetProperty("minPrice").GetDecimal()
            <= metadata.GetProperty("maxPrice").GetDecimal());
        Assert.Contains(metadata.GetProperty("facets").EnumerateArray(),
            facet => facet.GetProperty("attributeCode").GetString() == "screen_inches");

        // The price control labels options in the offers' native currency, never a guessed one.
        // The test fixture's laptop offers are priced in EGP.
        Assert.Equal("EGP", metadata.GetProperty("currencyCode").GetString());
    }

    [Fact]
    public async Task Boolean_filter_matches_only_the_linked_true_fact()
    {
        // A dedicated database keeps this mutation out of the shared read-only fixture catalogue.
        var databaseName = $"TechWise_Tests_{Guid.NewGuid():N}";
        using var factory = new SqlServerApiFactory(databaseName);

        try
        {
            using var client = factory.CreateClient();
            string productName;

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
                await db.Database.MigrateAsync();

                var now = DateTimeOffset.UtcNow;
                await ReferenceDataSeeder.SeedAsync(db, now);
                await DemoCatalogueSeeder.SeedAsync(db, now);
            }

            // Measure the baseline before mutating the dedicated database.
            var baselineIds = new HashSet<string>(StringComparer.Ordinal);
            using (var baseline = JsonDocument.Parse(await client.GetStringAsync(
                "/api/v1/catalog/products?category=headphones&attr=noise_cancelling:eq:true&page=1&pageSize=50")))
            {
                foreach (var item in baseline.RootElement.GetProperty("items").EnumerateArray())
                {
                    baselineIds.Add(item.GetProperty("product").GetProperty("productId").GetString()!);
                }
            }

            int baselineFalseTotal;
            using (var baselineFalse = JsonDocument.Parse(await client.GetStringAsync(
                "/api/v1/catalog/products?category=headphones&attr=noise_cancelling:eq:false&page=1&pageSize=50")))
            {
                baselineFalseTotal = baselineFalse.RootElement.GetProperty("total").GetInt32();
            }

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();

                var definition = await db.AttributeDefinitions
                    .SingleAsync(item => item.AttributeCode == "noise_cancelling");
                var product = await db.Products
                    .Where(item => item.Category!.CategoryCode == "headphones")
                    .Where(item => !baselineIds.Contains(item.ProductId.ToString()))
                    .OrderBy(item => item.Name)
                    .FirstAsync();

                productName = product.Name;
                db.ProductFacts.Add(new ProductFact
                {
                    ProductId = product.ProductId,
                    AttributeDefinitionId = definition.AttributeDefinitionId,
                    FactName = "Active noise cancelling",
                    BooleanValue = true,
                    NormalizedValue = "true",
                    ProducerTypeCode = ProducerTypeCodes.Retailer,
                    VerificationStatusCode = VerificationStatusCodes.Unverified,
                    ConfidenceLevelCode = ConfidenceLevelCodes.Unknown,
                    IsUnsourced = true,
                    RecordedAt = DateTimeOffset.UtcNow
                });

                await db.SaveChangesAsync();
            }

            var match = await client.GetAsync(
                "/api/v1/catalog/products?category=headphones&attr=noise_cancelling:eq:true&page=1&pageSize=50");
            Assert.Equal(HttpStatusCode.OK, match.StatusCode);
            using (var document = JsonDocument.Parse(await match.Content.ReadAsStringAsync()))
            {
                var root = document.RootElement;
                Assert.Equal(baselineIds.Count + 1, root.GetProperty("total").GetInt32());
                Assert.Contains(root.GetProperty("items").EnumerateArray(), item =>
                    item.GetProperty("product").GetProperty("name").GetString() == productName);
            }

            var opposite = await client.GetAsync(
                "/api/v1/catalog/products?category=headphones&attr=noise_cancelling:eq:false&page=1&pageSize=50");
            Assert.Equal(HttpStatusCode.OK, opposite.StatusCode);
            using (var document = JsonDocument.Parse(await opposite.Content.ReadAsStringAsync()))
            {
                // Adding a true fact never changes which products already record a false fact, even
                // when one product carries both (conflicting facts remain visible side by side).
                Assert.Equal(baselineFalseTotal, document.RootElement.GetProperty("total").GetInt32());
            }
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TechWiseDbContext>();
            await db.Database.EnsureDeletedAsync();
        }
    }
}
