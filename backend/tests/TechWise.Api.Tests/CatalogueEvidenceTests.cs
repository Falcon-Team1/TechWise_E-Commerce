using System.Net;
using System.Text.Json;

namespace TechWise.Api.Tests;

/// <summary>
/// Proves that image metadata and directional compatibility assertions come from the database,
/// and that an unasserted direction remains Unknown.
/// </summary>
[Collection("sqlserver")]
public sealed class CatalogueEvidenceTests(SqlServerFixture fixture)
{
    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private async Task<JsonElement> GetCatalogueAsync()
    {
        var response = await fixture.Client.GetAsync("/api/v1/catalog/products?page=1&pageSize=200");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private static JsonElement FindProduct(JsonElement catalogue, string modelNumber)
    {
        var items = catalogue.GetProperty("items").EnumerateArray();

        return items.Single(item =>
            item.GetProperty("product").GetProperty("modelNumber").GetString() == modelNumber)
            .GetProperty("product");
    }

    private async Task<JsonElement> EvaluateAsync(string subjectId, string targetId)
    {
        var response = await fixture.Client.GetAsync(
            $"/api/v1/compatibility?subjectProductId={subjectId}&targetProductId={targetId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    [Fact]
    public async Task Catalogue_products_without_a_real_photograph_return_an_honest_empty_gallery()
    {
        // The synthetic demo fixture is test-only data and no longer ships illustrative artwork.
        // The API must therefore return an empty image list rather than a fabricated picture.
        var catalogue = await GetCatalogueAsync();
        var product = FindProduct(catalogue, "FS15-4060");
        var images = product.GetProperty("images").EnumerateArray().ToList();

        Assert.Empty(images);
    }

    [Fact]
    public async Task Catalogue_query_filters_on_the_recorded_identity_instead_of_ignoring_the_term()
    {
        var matched = await fixture.Client.GetAsync("/api/v1/catalog/products?page=1&pageSize=50&query=Falcon");
        Assert.Equal(HttpStatusCode.OK, matched.StatusCode);
        var matchedBody = await ReadAsync(matched);

        Assert.True(matchedBody.GetProperty("total").GetInt32() > 0);
        Assert.All(
            matchedBody.GetProperty("items").EnumerateArray(),
            item =>
            {
                var product = item.GetProperty("product");
                var identity = string.Join(
                    ' ',
                    product.GetProperty("name").GetString(),
                    product.GetProperty("brand").GetString(),
                    product.GetProperty("modelNumber").GetString());

                Assert.Contains("Falcon", identity, StringComparison.OrdinalIgnoreCase);
            });

        var none = await fixture.Client.GetAsync("/api/v1/catalog/products?page=1&pageSize=50&query=no-such-model-xyz");
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        Assert.Equal(0, (await ReadAsync(none)).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Compatibility_is_directional_and_unknown_without_an_assertion()
    {
        var catalogue = await GetCatalogueAsync();
        var laptop = FindProduct(catalogue, "FS15-4060").GetProperty("productId").GetString()!;
        var monitor = FindProduct(catalogue, "VV27-QHD").GetProperty("productId").GetString()!;

        var forward = await EvaluateAsync(laptop, monitor);
        Assert.Equal("Compatible", forward.GetProperty("outcome").GetString());
        Assert.False(forward.GetProperty("isUnknown").GetBoolean());
        Assert.Contains("techwise-demo-compatibility/v1", forward.GetProperty("sourceReference").GetString());

        var reverse = await EvaluateAsync(monitor, laptop);
        Assert.Equal("Unknown", reverse.GetProperty("outcome").GetString());
        Assert.True(reverse.GetProperty("isUnknown").GetBoolean());
        Assert.Empty(reverse.GetProperty("conditions").EnumerateArray());
    }

    [Fact]
    public async Task Conditional_assertion_returns_its_conditions()
    {
        var catalogue = await GetCatalogueAsync();
        var creator = FindProduct(catalogue, "NP16-4070").GetProperty("productId").GetString()!;
        var monitor = FindProduct(catalogue, "VV27-QHD").GetProperty("productId").GetString()!;

        var verdict = await EvaluateAsync(creator, monitor);

        Assert.Equal("Conditional", verdict.GetProperty("outcome").GetString());
        Assert.NotEmpty(verdict.GetProperty("conditions").EnumerateArray());
    }
}
