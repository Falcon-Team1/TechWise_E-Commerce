using Microsoft.AspNetCore.Mvc;
using TechWise.Api.ErrorHandling;
using TechWise.Application.Catalog;
using TechWise.Application.Ownership;

namespace TechWise.Api.Controllers;

/// <summary>
/// Public product catalogue, product truth, and verified reviews. Every value is read from stored
/// facts; nothing is generated for display.
/// </summary>
[ApiController]
[Route("api/v1/catalog")]
[Produces("application/json")]
public sealed class CatalogController(ICatalogService catalog, IOwnershipService ownership) : ControllerBase
{
    [HttpGet("categories")]
    [ProducesResponseType<IReadOnlyList<CategorySummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategorySummary>>> GetCategories(CancellationToken cancellationToken) =>
        Ok(await catalog.GetCategoriesAsync(cancellationToken));

    /// <summary>
    /// Filter definitions for one category, derived from the facts recorded for its products.
    /// </summary>
    [HttpGet("facets")]
    [ProducesResponseType<IReadOnlyList<FacetDefinition>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FacetDefinition>>> GetFacets(
        [FromQuery] string? category,
        CancellationToken cancellationToken) =>
        Ok(await catalog.GetFacetsAsync(category ?? string.Empty, cancellationToken));

    /// <summary>
    /// Complete category filter metadata including database-derived brands, price bounds/options, and attribute facets.
    /// </summary>
    [HttpGet("filter-metadata")]
    [ProducesResponseType<CategoryFilterMetadata>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CategoryFilterMetadata>> GetFilterMetadata(
        [FromQuery] string? category,
        CancellationToken cancellationToken) =>
        Ok(await catalog.GetFilterMetadataAsync(category ?? string.Empty, cancellationToken));

    [HttpGet("products")]
    [ProducesResponseType<PagedResult<RankedProduct>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<RankedProduct>>> GetProducts(
        [FromQuery] string? category,
        [FromQuery] string? brand,
        [FromQuery] string? query,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] decimal? minRamGb,
        [FromQuery] decimal? minStorageGb,
        [FromQuery] decimal? minGpuTier,
        [FromQuery] decimal? minResolutionWidth,
        [FromQuery] decimal? minRefreshHz,
        [FromQuery] string[]? attrs,
        [FromQuery] string? sort,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var requirements = new StructuredRequirements
        {
            CategoryCode = category,
            Brand = brand,
            QueryText = query,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            MinRamGb = minRamGb,
            MinStorageGb = minStorageGb,
            MinGpuTier = minGpuTier,
            MinResolutionWidth = minResolutionWidth,
            MinRefreshHz = minRefreshHz,
            AttributeConstraints = ParseAttributeFilters(attrs)
        };

        var result = await catalog.QueryAsync(
            new ProductQuery(
                requirements,
                string.IsNullOrWhiteSpace(sort) ? "relevance" : sort,
                page <= 0 ? 1 : page,
                pageSize <= 0 ? 20 : pageSize),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Parses repeated <c>attrs=code:op:value</c> filters (op = gte, lte, eq). Only codes the backend
    /// recognises for the selected category are applied, and every value is typed before use.
    /// </summary>
    private static IReadOnlyList<AttributeConstraint> ParseAttributeFilters(string[]? filters)
    {
        var constraints = new List<AttributeConstraint>();

        foreach (var filter in filters ?? [])
        {
            if (string.IsNullOrWhiteSpace(filter))
            {
                continue;
            }

            var parts = filter.Split(':', 3, StringSplitOptions.TrimEntries);

            if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0]))
            {
                continue;
            }

            var code = parts[0];
            var operation = parts.Length == 2 ? "eq" : parts[1].ToLowerInvariant();
            var raw = parts.Length == 2 ? parts[1] : parts[2];

            if (bool.TryParse(raw, out var boolean))
            {
                constraints.Add(new AttributeConstraint(code, null, null, boolean, IsInferred: false));
                continue;
            }

            if (!decimal.TryParse(raw, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var number))
            {
                if (operation == "eq" && !string.IsNullOrWhiteSpace(raw))
                {
                    constraints.Add(new AttributeConstraint(code, null, null, null, IsInferred: false, TextValue: raw));
                }

                continue;
            }

            constraints.Add(operation switch
            {
                "gte" or "min" => new AttributeConstraint(code, number, null, null, IsInferred: false),
                "lte" or "max" => new AttributeConstraint(code, null, number, null, IsInferred: false),
                _ => new AttributeConstraint(code, number, number, null, IsInferred: false)
            });
        }

        return constraints;
    }

    [HttpGet("products/{productId:guid}")]
    [ProducesResponseType<ProductDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetail>> GetProduct(Guid productId, CancellationToken cancellationToken)
    {
        var product = await catalog.GetProductAsync(productId, cancellationToken);

        return product is null
            ? NotFound(ApiProblemFactory.Create(HttpContext, StatusCodes.Status404NotFound, detail: "The product does not exist."))
            : Ok(product);
    }

    [HttpGet("products/{productId:guid}/truth")]
    [ProducesResponseType<ProductTruth>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductTruth>> GetTruth(Guid productId, CancellationToken cancellationToken)
    {
        var truth = await catalog.GetTruthAsync(productId, cancellationToken);

        return truth is null
            ? NotFound(ApiProblemFactory.Create(HttpContext, StatusCodes.Status404NotFound, detail: "The product does not exist."))
            : Ok(truth);
    }

    [HttpGet("products/{productId:guid}/reviews")]
    [ProducesResponseType<IReadOnlyList<ReviewView>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ReviewView>>> GetReviews(Guid productId, CancellationToken cancellationToken) =>
        Ok(await ownership.GetReviewsAsync(productId, cancellationToken));
}
