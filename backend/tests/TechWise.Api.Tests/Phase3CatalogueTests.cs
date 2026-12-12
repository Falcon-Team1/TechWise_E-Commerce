using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Catalog;
using TechWise.Infrastructure.Persistence;
using TechWise.Infrastructure.Search;

namespace TechWise.Api.Tests;

/// <summary>
/// Phase 3 catalogue-expansion contracts. The live catalogue still has no verified non-electronics
/// source bundle, so the import path is proven with clearly labelled test-only bundles. These
/// products never enter the reviewed catalogue: the temporary bundle is deleted after each test.
/// </summary>
[Collection("sqlserver")]
public sealed class Phase3CatalogueTests(SqlServerFixture fixture)
{
    private static async Task<CatalogueImportResult> ImportJsonAsync(
        TechWiseDbContext context,
        string json)
    {
        var path = Path.Combine(Path.GetTempPath(), $"techwise-phase3-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(path, json);

        try
        {
            var importer = new CatalogueImporter(context);
            return await importer.ImportAsync(path, DateTimeOffset.UtcNow);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task New_bundles_must_give_every_fact_an_explicit_attribute_key()
    {
        var context = await fixture.CreateContextAsync();

        var result = await ImportJsonAsync(context, """
        {
          "products": [
            {
              "name": "P3 Strict Book",
              "brand": "Test Publisher",
              "modelNumber": "P3-STRICT-BOOK",
              "categoryCode": "books",
              "price": 10,
              "currency": "USD",
              "sourceUrl": "https://catalogue.test.invalid/books/strict",
              "facts": [
                { "name": "Author", "valueType": "text", "textValue": "Test Author" }
              ]
            }
          ]
        }
        """);

        Assert.Equal(0, result.Created);
        Assert.Equal(1, result.Skipped);
        Assert.Contains(result.Messages, message => message.Contains("missing attributeKey", StringComparison.Ordinal));

        var created = await context.Products.AsNoTracking()
            .AnyAsync(product => product.ModelNumber == "P3-STRICT-BOOK");
        Assert.False(created);
    }

    [Fact]
    public async Task New_bundles_cannot_use_the_legacy_attribute_code_alias()
    {
        var context = await fixture.CreateContextAsync();

        var result = await ImportJsonAsync(context, """
        {
          "products": [
            {
              "name": "P3 Alias Book",
              "brand": "Test Publisher",
              "modelNumber": "P3-ALIAS-BOOK",
              "categoryCode": "books",
              "price": 10,
              "currency": "USD",
              "sourceUrl": "https://catalogue.test.invalid/books/alias",
              "facts": [
                { "attributeCode": "author", "name": "Author", "valueType": "text", "textValue": "Test Author" }
              ]
            }
          ]
        }
        """);

        Assert.Equal(0, result.Created);
        Assert.Equal(1, result.Skipped);
        Assert.Contains(result.Messages, message => message.Contains("missing attributeKey", StringComparison.Ordinal));

        var created = await context.Products.AsNoTracking()
            .AnyAsync(product => product.ModelNumber == "P3-ALIAS-BOOK");
        Assert.False(created);
    }

    [Fact]
    public async Task Legacy_bundles_can_opt_into_display_name_matching_and_report_it()
    {
        var context = await fixture.CreateContextAsync();

        var result = await ImportJsonAsync(context, """
        {
          "allowDisplayNameAttributeMatching": true,
          "products": [
            {
              "name": "P3 Legacy Book",
              "brand": "Test Publisher",
              "modelNumber": "P3-LEGACY-BOOK",
              "categoryCode": "books",
              "price": 10,
              "currency": "USD",
              "sourceUrl": "https://catalogue.test.invalid/books/legacy",
              "facts": [
                { "name": "Author", "valueType": "text", "textValue": "Test Author" }
              ]
            }
          ]
        }
        """);

        Assert.Equal(1, result.Created);
        Assert.Contains(result.Messages, message => message.Contains("legacy display-name", StringComparison.Ordinal));

        var product = await context.Products.AsNoTracking()
            .Include(item => item.Facts)
            .ThenInclude(fact => fact.AttributeDefinition)
            .SingleAsync(item => item.ModelNumber == "P3-LEGACY-BOOK");

        var fact = Assert.Single(product.Facts);
        Assert.Equal("author", fact.AttributeDefinition?.AttributeCode);
        Assert.Equal("Test Author", fact.TextValue);
        Assert.Equal("test author", fact.NormalizedValue);
    }

    [Fact]
    public async Task Importer_creates_one_source_backed_product_in_each_new_category()
    {
        var context = await fixture.CreateContextAsync();

        var result = await ImportJsonAsync(context, """
        {
          "products": [
            {
              "name": "P3 Test Book",
              "brand": "Test Publisher",
              "modelNumber": "P3-BOOK",
              "categoryCode": "books",
              "price": 12.50,
              "currency": "USD",
              "sourceUrl": "https://catalogue.test.invalid/books/test-book",
              "facts": [
                { "attributeKey": "author", "name": "Author", "valueType": "text", "textValue": "Test Author" },
                { "attributeKey": "pages", "name": "Pages", "valueType": "number", "numericValue": 320 },
                { "attributeKey": "isbn", "name": "ISBN", "valueType": "text", "textValue": "test-isbn-0001" }
              ]
            },
            {
              "name": "P3 Test Serum",
              "brand": "Test Beauty",
              "modelNumber": "P3-BEAUTY",
              "categoryCode": "beauty",
              "price": 24.00,
              "currency": "EUR",
              "sourceUrl": "https://catalogue.test.invalid/beauty/test-serum",
              "facts": [
                { "attributeKey": "product_type", "name": "Product type", "valueType": "text", "textValue": "Serum" },
                { "attributeKey": "volume_ml", "name": "Volume", "valueType": "number", "numericValue": 30 },
                { "attributeKey": "vegan", "name": "Vegan", "valueType": "boolean", "booleanValue": true }
              ]
            },
            {
              "name": "P3 Test Kettle",
              "brand": "Test Home",
              "modelNumber": "P3-HOME",
              "categoryCode": "home_kitchen",
              "price": 49.99,
              "currency": "GBP",
              "sourceUrl": "https://catalogue.test.invalid/home/test-kettle",
              "facts": [
                { "attributeKey": "capacity_l", "name": "Capacity", "valueType": "number", "numericValue": 1.7 },
                { "attributeKey": "wattage_w", "name": "Wattage", "valueType": "number", "numericValue": 1500 },
                { "attributeKey": "dishwasher_safe", "name": "Dishwasher safe", "valueType": "boolean", "booleanValue": false }
              ]
            },
            {
              "name": "P3 Test Runner",
              "brand": "Test Sports",
              "modelNumber": "P3-SPORTS",
              "categoryCode": "sports_outdoor",
              "price": 35.00,
              "currency": "USD",
              "sourceUrl": "https://catalogue.test.invalid/sports/test-runner",
              "facts": [
                { "attributeKey": "sport", "name": "Sport / use case", "valueType": "text", "textValue": "Running" },
                { "attributeKey": "size", "name": "Size", "valueType": "text", "textValue": "M" },
                { "attributeKey": "weight_kg", "name": "Weight", "valueType": "number", "numericValue": 0.25 },
                { "attributeKey": "waterproof", "name": "Waterproof", "valueType": "boolean", "booleanValue": true }
              ]
            }
          ]
        }
        """);

        Assert.Equal(4, result.Created);
        Assert.Equal(0, result.Skipped);

        var expected = new[]
        {
            ("P3-BOOK", "books", "author", "test author", "USD", 12.50m),
            ("P3-BEAUTY", "beauty", "product_type", "serum", "EUR", 24.00m),
            ("P3-HOME", "home_kitchen", "capacity_l", null, "GBP", 49.99m),
            ("P3-SPORTS", "sports_outdoor", "sport", "running", "USD", 35.00m)
        };

        foreach (var (model, categoryCode, attributeCode, normalized, currency, price) in expected)
        {
            var product = await context.Products.AsNoTracking()
                .Include(item => item.Category)
                .Include(item => item.Facts)
                .ThenInclude(fact => fact.AttributeDefinition)
                .SingleAsync(item => item.ModelNumber == model);

            Assert.Equal(categoryCode, product.Category?.CategoryCode);
            Assert.Equal(currency, product.CurrencyCode);
            Assert.Equal(price, product.ReferencePrice);

            var fact = Assert.Single(
                product.Facts,
                candidate => candidate.AttributeDefinition?.AttributeCode == attributeCode);
            Assert.Equal(normalized, fact.NormalizedValue);

            var source = await context.ProductSources.AsNoTracking()
                .SingleAsync(item => item.ProductSourceId == fact.PrimarySourceId);
            Assert.StartsWith("https://catalogue.test.invalid/", source.SourceReference);
            Assert.Equal(ProductSourceTypeCodes.Retailer, source.SourceTypeCode);
        }
    }

    [Fact]
    public async Task New_categories_expose_definition_driven_schema_and_are_not_compatible()
    {
        var context = await fixture.CreateContextAsync();

        var result = await ImportJsonAsync(context, """
        {
          "products": [
            {
              "name": "P3 Schema Book One",
              "brand": "Test Publisher",
              "modelNumber": "P3-SCHEMA-1",
              "categoryCode": "books",
              "price": 9.99,
              "currency": "USD",
              "sourceUrl": "https://catalogue.test.invalid/books/schema-1",
              "facts": [
                { "attributeKey": "author", "name": "Author", "valueType": "text", "textValue": "Test Author" },
                { "attributeKey": "pages", "name": "Pages", "valueType": "number", "numericValue": 210 },
                { "attributeKey": "genre", "name": "Genre", "valueType": "text", "textValue": "Fiction" }
              ]
            },
            {
              "name": "P3 Schema Book Two",
              "brand": "Test Publisher",
              "modelNumber": "P3-SCHEMA-2",
              "categoryCode": "books",
              "price": 11.99,
              "currency": "USD",
              "sourceUrl": "https://catalogue.test.invalid/books/schema-2",
              "facts": [
                { "attributeKey": "author", "name": "Author", "valueType": "text", "textValue": "Another Author" },
                { "attributeKey": "pages", "name": "Pages", "valueType": "number", "numericValue": 280 },
                { "attributeKey": "genre", "name": "Genre", "valueType": "text", "textValue": "History" }
              ]
            }
          ]
        }
        """);

        Assert.Equal(2, result.Created);

        var schema = await CatalogueSchemaBuilder.BuildAsync(context);
        var books = Assert.Single(schema.Categories, category => category.Code == "books");

        var author = Assert.Single(books.Fields, field => field.AttributeCode == "author");
        Assert.Equal(AttributeFacetTypeCodes.MultiSelect, author.FacetType);
        Assert.True(author.IsFilterable);

        var pages = Assert.Single(books.Fields, field => field.AttributeCode == "pages");
        Assert.Equal("number", pages.Kind);
        Assert.Equal(AttributeFacetTypeCodes.Range, pages.FacetType);

        var genre = Assert.Single(books.Fields, field => field.AttributeCode == "genre");
        Assert.NotNull(genre.AllowedValues);
        Assert.Contains("Fiction", genre.AllowedValues!);
        Assert.Contains("History", genre.AllowedValues!);

        var categoriesResponse = await fixture.Client.GetAsync("/api/v1/catalog/categories");
        Assert.Equal(HttpStatusCode.OK, categoriesResponse.StatusCode);

        using var categoriesDocument = JsonDocument.Parse(await categoriesResponse.Content.ReadAsStringAsync());
        var categories = categoriesDocument.RootElement.EnumerateArray().ToList();

        foreach (var code in new[] { "books", "beauty", "home_kitchen", "sports_outdoor" })
        {
            var category = Assert.Single(
                categories,
                item => item.GetProperty("categoryCode").GetString() == code);
            Assert.False(category.GetProperty("capabilities").GetProperty("supportsCompatibility").GetBoolean());
        }

        var productIds = await context.Products.AsNoTracking()
            .Where(product => product.ModelNumber == "P3-SCHEMA-1" || product.ModelNumber == "P3-SCHEMA-2")
            .Select(product => product.ProductId)
            .ToListAsync();
        Assert.Equal(2, productIds.Count);

        // The product page relies on the detail payload, not only the categories payload.
        var detailResponse = await fixture.Client.GetAsync($"/api/v1/catalog/products/{productIds[0]}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);

        using var detailDocument = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        Assert.False(
            detailDocument.RootElement
                .GetProperty("capabilities")
                .GetProperty("supportsCompatibility")
                .GetBoolean());

        var verdictResponse = await fixture.Client.GetAsync(
            $"/api/v1/compatibility?subjectProductId={productIds[0]}&targetProductId={productIds[1]}");
        Assert.Equal(HttpStatusCode.OK, verdictResponse.StatusCode);

        using var verdictDocument = JsonDocument.Parse(await verdictResponse.Content.ReadAsStringAsync());
        var verdict = verdictDocument.RootElement;

        Assert.Equal("NotApplicable", verdict.GetProperty("outcome").GetString());
        Assert.True(verdict.GetProperty("isNotApplicable").GetBoolean());
        Assert.False(verdict.GetProperty("isUnknown").GetBoolean());
    }
}
