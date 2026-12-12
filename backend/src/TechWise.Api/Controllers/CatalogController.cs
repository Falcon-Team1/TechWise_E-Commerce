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
public sealed class CatalogController(ICatalogService catalog, IOwnershipService ownership, IOfferService offers) : ControllerBase
{
    [HttpGet("categories")]
    [ProducesResponseType<IReadOnlyList<CategorySummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategorySummary>>> GetCategories(CancellationToken cancellationToken) =>
        Ok(await catalog.GetCategoriesAsync(cancellationToken));

    /// <summary>
    /// Typed filter definitions for one category, derived from its declared
    /// <c>AttributeDefinition</c> schema. Counts and numeric bounds reflect the active filters (the
    /// facet's own constraint is excluded so alternatives remain visible).
    /// </summary>
    [HttpGet("facets")]
    [ProducesResponseType<IReadOnlyList<FacetDefinition>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<FacetDefinition>>> GetFacets(
        [FromQuery] string? category,
        [FromQuery] string[]? brand,
        [FromQuery] string? query,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] string[]? attr,
        [FromQuery] string[]? attrs,
        [FromQuery] string? currency,
        CancellationToken cancellationToken)
    {
        var requirements = BuildFilterRequirements(category, brand, query, minPrice, maxPrice, attr, attrs, currency);
        var validation = await catalog.ValidateFiltersAsync(requirements, cancellationToken);

        return validation.IsValid
            ? Ok(await catalog.GetFacetsAsync(category ?? string.Empty, requirements, cancellationToken))
            : ApiValidation.ValidationProblem(HttpContext, validation);
    }

    /// <summary>
    /// Complete category filter metadata including database-derived brands, price bounds/options, and
    /// attribute facets. Active filters narrow the facet counts.
    /// </summary>
    [HttpGet("filter-metadata")]
    [ProducesResponseType<CategoryFilterMetadata>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CategoryFilterMetadata>> GetFilterMetadata(
        [FromQuery] string? category,
        [FromQuery] string[]? brand,
        [FromQuery] string? query,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] string[]? attr,
        [FromQuery] string[]? attrs,
        [FromQuery] string? currency,
        CancellationToken cancellationToken)
    {
        var requirements = BuildFilterRequirements(category, brand, query, minPrice, maxPrice, attr, attrs, currency);
        var validation = await catalog.ValidateFiltersAsync(requirements, cancellationToken);

        return validation.IsValid
            ? Ok(await catalog.GetFilterMetadataAsync(category ?? string.Empty, requirements, cancellationToken))
            : ApiValidation.ValidationProblem(HttpContext, validation);
    }

    [HttpGet("products")]
    [ProducesResponseType<PagedResult<RankedProduct>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<RankedProduct>>> GetProducts(
        [FromQuery] string? category,
        [FromQuery] string[]? brand,
        [FromQuery] string? query,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] decimal? minRamGb,
        [FromQuery] decimal? minStorageGb,
        [FromQuery] decimal? minGpuTier,
        [FromQuery] decimal? minResolutionWidth,
        [FromQuery] decimal? minRefreshHz,
        [FromQuery] string[]? attr,
        [FromQuery] string[]? attrs,
        [FromQuery] string? currency,
        [FromQuery] string? sort,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var requirements = BuildFilterRequirements(category, brand, query, minPrice, maxPrice, attr, attrs, currency) with
        {
            MinRamGb = minRamGb,
            MinStorageGb = minStorageGb,
            MinGpuTier = minGpuTier,
            MinResolutionWidth = minResolutionWidth,
            MinRefreshHz = minRefreshHz
        };

        // Unknown fields, non-filterable fields, wrong value types, and undeclared enum values are
        // rejected before any query runs. The same typed execution path then handles the request.
        var validation = await catalog.ValidateFiltersAsync(requirements, cancellationToken);

        if (!validation.IsValid)
        {
            return ApiValidation.ValidationProblem(HttpContext, validation);
        }

        var result = await catalog.QueryAsync(
            new ProductQuery(
                requirements,
                string.IsNullOrWhiteSpace(sort) ? "relevance" : sort,
                page <= 0 ? 1 : page,
                pageSize <= 0 ? 20 : pageSize),
            cancellationToken);

        return Ok(result);
    }

    private static StructuredRequirements BuildFilterRequirements(
        string? category,
        string[]? brand,
        string? query,
        decimal? minPrice,
        decimal? maxPrice,
        string[]? attr,
        string[]? attrs,
        string? currency = null) => new()
        {
            CategoryCode = category,
            Brands = (brand ?? [])
                .Select(value => value.Trim())
                .Where(value => value.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList(),
            QueryText = query,
            CurrencyCode = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            AttributeConstraints = ParseAttributeFilters((attr ?? []).Concat(attrs ?? []))
        };

    /// <summary>
    /// Parses repeated <c>attr=code:op:value</c> filters (op = eq, contains, min/gte, max/lte).
    /// Every value is typed before use; validation against the category schema happens in the
    /// service layer so an unknown field or value is rejected rather than silently ignored.
    /// </summary>
    private static IReadOnlyList<AttributeConstraint> ParseAttributeFilters(IEnumerable<string>? filters)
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
            var operation = parts.Length == 2 ? "legacy" : parts[1].ToLowerInvariant();
            var raw = parts.Length == 2 ? parts[1] : parts[2];

            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            if (bool.TryParse(raw, out var boolean))
            {
                constraints.Add(new AttributeConstraint(code, null, null, boolean, IsInferred: false));
                continue;
            }

            var hasNumber = decimal.TryParse(
                raw,
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out var number);

            constraints.Add(operation switch
            {
                "gt" when hasNumber =>
                    new AttributeConstraint(code, number, null, null, IsInferred: false, Operator: "gt"),
                "gte" or "min" when hasNumber =>
                    new AttributeConstraint(code, number, null, null, IsInferred: false, Operator: "gte"),
                "lt" when hasNumber =>
                    new AttributeConstraint(code, number, null, null, IsInferred: false, Operator: "lt"),
                "lte" or "max" when hasNumber =>
                    new AttributeConstraint(code, number, null, null, IsInferred: false, Operator: "lte"),
                "contains" =>
                    new AttributeConstraint(code, null, null, null, IsInferred: false, TextValue: raw),
                "eq" when hasNumber =>
                    new AttributeConstraint(code, number, number, null, IsInferred: false, Operator: "eq"),
                "eq" =>
                    new AttributeConstraint(code, null, null, null, IsInferred: false, TextValue: raw, Operator: "eq"),
                "legacy" when hasNumber =>
                    new AttributeConstraint(code, number, number, null, IsInferred: false),
                _ =>
                    new AttributeConstraint(code, null, null, null, IsInferred: false, TextValue: raw)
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

    /// <summary>
    /// Every recorded offer for one product, newest observation last. Native prices and currencies
    /// are returned as recorded; no conversion is applied.
    /// </summary>
    [HttpGet("products/{productId:guid}/offers")]
    [ProducesResponseType<IReadOnlyList<ProductOfferView>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ProductOfferView>>> GetOffers(
        Guid productId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await offers.GetOffersAsync(productId, cancellationToken));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: exception.Message));
        }
    }

    /// <summary>
    /// The reference offer and cheaper matching offers from other suppliers. Selecting a reference
    /// offer is explicit; when it is omitted the cheapest available offer is used and returned.
    /// </summary>
    [HttpGet("products/{productId:guid}/offers/best-deal")]
    [ProducesResponseType<ProductOfferComparison>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductOfferComparison>> GetBestDeal(
        Guid productId,
        [FromQuery] Guid? referenceOfferId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await offers.CompareAsync(productId, referenceOfferId, cancellationToken));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status404NotFound,
                detail: exception.Message));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(ApiProblemFactory.Create(
                HttpContext,
                StatusCodes.Status400BadRequest,
                detail: exception.Message,
                code: "invalid_offer_reference"));
        }
    }
}
