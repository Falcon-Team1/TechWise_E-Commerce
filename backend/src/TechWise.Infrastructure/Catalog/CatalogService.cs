using Microsoft.EntityFrameworkCore;
using TechWise.Application.Catalog;
using TechWise.Application.Validation;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;
using ProductTruthContract = TechWise.Application.Catalog.ProductTruth;

namespace TechWise.Infrastructure.Catalog;

/// <summary>
/// Deterministic catalogue queries. Every filter is translated to SQL; no filtering happens in the
/// browser and no AI provider participates in a result set.
/// </summary>
public sealed class CatalogService(TechWiseDbContext context) : ICatalogService
{
    private const string DemoSourceType = "DemoDataset";

    public async Task<IReadOnlyList<CategorySummary>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await context.Categories
            .AsNoTracking()
            .OrderBy(category => category.DisplayOrder)
            .Select(category => new CategorySummary(
                category.CategoryCode,
                category.Name,
                category.Products.Count(product => product.StatusCode == ProductStatusCodeCodes.Published),
                new CategoryCapabilities(
                    category.SupportsCompatibility,
                    category.SupportsConditionGrading,
                    category.SupportsSerialEvidence,
                    category.SupportsExpiryOrShelfLife,
                    category.SupportsEditionOrFormat,
                    category.SupportsResale)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<IReadOnlyList<FacetDefinition>> GetFacetsAsync(
        string categoryCode,
        CancellationToken cancellationToken = default) =>
        GetFacetsAsync(categoryCode, null, cancellationToken);

    public async Task<IReadOnlyList<FacetDefinition>> GetFacetsAsync(
        string categoryCode,
        StructuredRequirements? filters,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(categoryCode))
        {
            return [];
        }

        var schema = await LoadAttributeSchemaAsync(categoryCode, cancellationToken).ConfigureAwait(false);
        var facets = new List<FacetDefinition>();

        foreach (var attribute in schema.Where(row => row.IsFilterable))
        {
            // A facet's own constraint is excluded from its counts, so the values it shows are the
            // alternatives still available after the rest of the query is applied.
            var scoped = ApplyStructuredFilters(
                PublishedProducts(categoryCode),
                filters,
                attribute.Code);

            var dataType = AttributeValueTypeCodes.Normalise(attribute.ValueTypeCode);
            decimal? min = null;
            decimal? max = null;
            IReadOnlyList<decimal>? numericOptions = null;
            IReadOnlyList<FacetValue> values = [];

            if (dataType == AttributeValueTypeCodes.Number)
            {
                var numbers = await scoped
                    .SelectMany(product => product.Facts)
                    .Where(fact => fact.AttributeDefinitionId == attribute.Id && fact.NumericValue != null)
                    .Select(fact => fact.NumericValue!.Value)
                    .Distinct()
                    .OrderBy(value => value)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

                if (numbers.Count > 0)
                {
                    min = numbers[0];
                    max = numbers[^1];
                    var options = numbers.Count <= 8
                        ? numbers
                        : [
                            ..numbers.Where((_, index) => index % Math.Max(1, numbers.Count / 6) == 0),
                            numbers[^1]
                        ];
                    numericOptions = options.Distinct().OrderBy(value => value).ToList();
                }
            }
            else
            {
                var rows = await scoped
                    .SelectMany(product => product.Facts)
                    .Where(fact => fact.AttributeDefinitionId == attribute.Id && !fact.IsSuperseded)
                    .Select(fact => new
                    {
                        fact.ProductId,
                        fact.TextValue,
                        fact.NormalizedValue,
                        fact.BooleanValue
                    })
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

                if (dataType == AttributeValueTypeCodes.Boolean)
                {
                    var trueCount = 0;
                    var falseCount = 0;

                    foreach (var row in rows)
                    {
                        var flag = row.BooleanValue;
                        if (flag is null)
                        {
                            var literal = row.NormalizedValue ?? row.TextValue;
                            flag = bool.TryParse(literal, out var parsed) ? parsed : null;
                        }

                        if (flag == true)
                        {
                            trueCount++;
                        }
                        else if (flag == false)
                        {
                            falseCount++;
                        }
                    }

                    values =
                    [
                        new FacetValue("true", trueCount),
                        new FacetValue("false", falseCount)
                    ];
                }
                else
                {
                    var observed = rows
                        .Where(row => !string.IsNullOrWhiteSpace(row.TextValue ?? row.NormalizedValue))
                        .GroupBy(
                            row => (row.TextValue ?? row.NormalizedValue)!.Trim(),
                            StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(
                            group => group.Key,
                            group => group.Select(row => row.ProductId).Distinct().Count(),
                            StringComparer.OrdinalIgnoreCase);

                    var ordered = new List<FacetValue>();

                    if (attribute.AllowedValues.Count > 0)
                    {
                        foreach (var allowed in attribute.AllowedValues)
                        {
                            ordered.Add(new FacetValue(allowed, observed.GetValueOrDefault(allowed)));
                        }

                        // Recorded values outside the declared set stay visible rather than being
                        // silently dropped or mapped onto an allowed value.
                        ordered.AddRange(observed
                            .Where(entry => !attribute.AllowedValues.Contains(entry.Key, StringComparer.OrdinalIgnoreCase))
                            .OrderByDescending(entry => entry.Value)
                            .ThenBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                            .Take(12)
                            .Select(entry => new FacetValue(entry.Key, entry.Value)));
                    }
                    else
                    {
                        ordered.AddRange(observed
                            .OrderByDescending(entry => entry.Value)
                            .ThenBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                            .Take(20)
                            .Select(entry => new FacetValue(entry.Key, entry.Value)));
                    }

                    values = ordered;
                }
            }

            var facetType = string.IsNullOrWhiteSpace(attribute.FacetTypeCode)
                || attribute.FacetTypeCode == AttributeFacetTypeCodes.None
                ? AttributeFacetTypeCodes.FromValueType(attribute.ValueTypeCode, attribute.IsFilterable)
                : attribute.FacetTypeCode;

            facets.Add(new FacetDefinition(
                attribute.Code,
                attribute.DisplayName,
                dataType == AttributeValueTypeCodes.Number
                    ? "number"
                    : dataType == AttributeValueTypeCodes.Boolean ? "boolean" : "text",
                attribute.UnitCode,
                min,
                max,
                values,
                numericOptions,
                facetType,
                attribute.IsFilterable,
                dataType,
                attribute.DisplayOrder));
        }

        return facets
            .OrderBy(facet => facet.DisplayOrder)
            .ThenBy(facet => facet.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<CategoryFilterMetadata> GetFilterMetadataAsync(
        string categoryCode,
        CancellationToken cancellationToken = default) =>
        GetFilterMetadataAsync(categoryCode, null, cancellationToken);

    public async Task<CategoryFilterMetadata> GetFilterMetadataAsync(
        string categoryCode,
        StructuredRequirements? filters,
        CancellationToken cancellationToken = default)
    {
        var category = await context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CategoryCode == categoryCode, cancellationToken)
            .ConfigureAwait(false);

        // Visible brands must not be narrowed by the brand selection itself, otherwise a user could
        // never switch to another brand.
        var brandScope = filters is null
            ? null
            : filters with { Brand = null, Brands = [] };
        var brandData = await ApplyStructuredFilters(PublishedProducts(categoryCode), brandScope)
            .Select(product => product.BrandReference)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var brands = brandData
            .Select(brand => brand?.Trim())
            .Where(brand => !string.IsNullOrWhiteSpace(brand))
            .Select(brand => brand!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(brand => brand, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Price bounds likewise ignore the selected price ceiling so the full range stays visible.
        var priceScope = filters is null
            ? null
            : filters with { MinPrice = null, MaxPrice = null };
        var priceRows = await ApplyStructuredFilters(PublishedProducts(categoryCode), priceScope)
            .Where(product => product.ReferencePrice != null && product.ReferencePrice > 0)
            .Select(product => new { Price = product.ReferencePrice!.Value, product.CurrencyCode })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var prices = priceRows
            .Select(row => row.Price)
            .Distinct()
            .OrderBy(price => price)
            .ToList();

        // A single category normally records one native currency. The unfiltered catalogue mixes
        // GBP and USD, so a raw ceiling there would compare different currencies. In that case the
        // price facet is withheld instead of being labelled with an invented currency.
        var currencyCodes = priceRows
            .Select(row => row.CurrencyCode)
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var currencyCode = currencyCodes.Count == 1 ? currencyCodes[0] : null;

        decimal? minPrice = currencyCode is not null && prices.Count > 0 ? prices.Min() : null;
        decimal? maxPrice = currencyCode is not null && prices.Count > 0 ? prices.Max() : null;

        var priceOptions = new List<decimal>();
        if (currencyCode is not null && prices.Count > 0)
        {
            priceOptions = prices.Count <= 8
                ? prices
                : [
                    ..prices.Where((_, idx) => idx % Math.Max(1, prices.Count / 6) == 0),
                    prices.Last()
                ];
            priceOptions = priceOptions.Distinct().OrderBy(p => p).ToList();
        }

        var facets = await GetFacetsAsync(categoryCode ?? string.Empty, filters, cancellationToken).ConfigureAwait(false);

        return new CategoryFilterMetadata(
            categoryCode ?? string.Empty,
            category?.Name ?? (string.IsNullOrWhiteSpace(categoryCode) ? "All Products" : categoryCode),
            brands,
            minPrice,
            maxPrice,
            priceOptions,
            facets,
            currencyCode);
    }

    public async Task<ValidationResult> ValidateFiltersAsync(
        StructuredRequirements requirements,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requirements);

        if (!string.IsNullOrWhiteSpace(requirements.CurrencyCode))
        {
            var code = requirements.CurrencyCode.Trim();

            if (code.Length != 3 || !code.All(character => character is >= 'A' and <= 'Z'))
            {
                return ValidationResult.Invalid(
                    new ValidationFailure("currency", "invalid", "Use a three-letter ISO 4217 currency code such as EGP."));
            }
        }

        if (string.IsNullOrWhiteSpace(requirements.CategoryCode))
        {
            return ValidationResult.Success;
        }

        var schema = await LoadAttributeSchemaAsync(requirements.CategoryCode, cancellationToken).ConfigureAwait(false);
        var byCode = schema.ToDictionary(row => row.Code, row => row, StringComparer.OrdinalIgnoreCase);
        var failures = new List<ValidationFailure>();

        foreach (var group in requirements.AttributeConstraints
                     .GroupBy(constraint => constraint.AttributeCode, StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(group.Key))
            {
                failures.Add(new ValidationFailure("attr", "invalid_attribute", "An attribute filter has no attribute code."));
                continue;
            }

            if (!byCode.TryGetValue(group.Key, out var attribute))
            {
                failures.Add(new ValidationFailure(
                    $"attr.{group.Key}",
                    "unknown_attribute",
                    $"'{group.Key}' is not a filterable attribute in this category."));
                continue;
            }

            if (!attribute.IsFilterable)
            {
                failures.Add(new ValidationFailure(
                    $"attr.{group.Key}",
                    "not_filterable",
                    $"'{group.Key}' is declared for this category but is not filterable."));
                continue;
            }

            var dataType = AttributeValueTypeCodes.Normalise(attribute.ValueTypeCode);

            foreach (var constraint in group)
            {
                switch (dataType)
                {
                    case AttributeValueTypeCodes.Number:
                        if (constraint.BooleanValue is not null || !string.IsNullOrWhiteSpace(constraint.TextValue))
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_value_type",
                                $"'{group.Key}' accepts a numeric range."));
                        }
                        else if (constraint.MinValue is null && constraint.MaxValue is null)
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_value",
                                $"'{group.Key}' requires a minimum or maximum value."));
                        }
                        else if (constraint.MinValue is { } low
                            && constraint.MaxValue is { } high
                            && low > high)
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_range",
                                $"The minimum for '{group.Key}' cannot exceed its maximum."));
                        }
                        else if (!string.IsNullOrWhiteSpace(constraint.Operator)
                            && constraint.Operator.Trim().ToLowerInvariant() is not ("gt" or "gte" or "lt" or "lte" or "eq" or "between"))
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_operator",
                                $"'{constraint.Operator}' is not a supported numeric operator."));
                        }
                        else if ((constraint.Operator?.Trim().ToLowerInvariant() is "gt" or "gte" or "lt" or "lte" or "eq")
                            && constraint.MinValue is null)
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_value",
                                $"'{group.Key}' requires a comparison value."));
                        }

                        break;

                    case AttributeValueTypeCodes.Boolean:
                        if (constraint.BooleanValue is null)
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_value_type",
                                $"'{group.Key}' accepts true or false."));
                        }

                        break;

                    case AttributeValueTypeCodes.Enum:
                        var candidate = constraint.TextValue?.Trim();
                        if (string.IsNullOrWhiteSpace(candidate))
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_value_type",
                                $"'{group.Key}' requires one of its declared values."));
                        }
                        else if (!attribute.AllowedValues.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_enum_value",
                                $"'{candidate}' is not a declared value for '{group.Key}'."));
                        }

                        break;

                    default:
                        if (string.IsNullOrWhiteSpace(constraint.TextValue))
                        {
                            failures.Add(new ValidationFailure(
                                $"attr.{group.Key}",
                                "invalid_value_type",
                                $"'{group.Key}' accepts a text value."));
                        }

                        break;
                }
            }
        }

        return ValidationResult.Invalid(failures);
    }

    public async Task<PagedResult<RankedProduct>> QueryAsync(ProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var requirements = query.Requirements;
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var validAttributeCodes = (await context.AttributeDefinitions
                .AsNoTracking()
                .Where(definition => requirements.CategoryCode == null
                    || definition.PrimaryCategory!.CategoryCode == requirements.CategoryCode)
                .Select(definition => definition.AttributeCode)
                .Distinct()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // The public controller rejects unknown fields before this point. Internal callers (the
        // deterministic and AI search paths) stay tolerant for now, so a stale or unmapped code is
        // ignored rather than silently matched against every product.
        var effectiveRequirements = requirements with
        {
            AttributeConstraints = requirements.AttributeConstraints
                .Where(constraint => validAttributeCodes.Contains(constraint.AttributeCode))
                .ToList()
        };

        var products = ApplyStructuredFilters(
            PublishedProducts(requirements.CategoryCode),
            effectiveRequirements);

        // The zero-AI exact lookup pins the query to one product. It runs before any text or
        // attribute filter so a broad LIKE cannot turn an exact model match into a different item.
        if (requirements.ExactProductId is { } exactProductId)
        {
            products = products.Where(product => product.ProductId == exactProductId);
        }

        // Fact constraints address raw imported fact names (or an attribute code) and therefore also
        // cover facts that were never mapped to a normalized attribute definition.
        foreach (var constraint in requirements.FactConstraints)
        {
            var field = constraint.Field.Trim().ToLowerInvariant();
            var text = constraint.TextValue?.Trim().ToLowerInvariant();

            switch (constraint.Operator)
            {
                case "contains" when !string.IsNullOrWhiteSpace(text):
                    products = products.Where(product => product.Facts.Any(fact =>
                        !fact.IsSuperseded
                        && ((fact.AttributeDefinition != null && fact.AttributeDefinition.AttributeCode.ToLower() == field)
                            || fact.FactName.ToLower() == field)
                        && ((fact.NormalizedValue != null && fact.NormalizedValue.Contains(text))
                            || (fact.NormalizedValue == null
                                && fact.TextValue != null
                                && fact.TextValue.ToLower().Contains(text)))));
                    break;

                case "equals" when !string.IsNullOrWhiteSpace(text):
                    products = products.Where(product => product.Facts.Any(fact =>
                        !fact.IsSuperseded
                        && ((fact.AttributeDefinition != null && fact.AttributeDefinition.AttributeCode.ToLower() == field)
                            || fact.FactName.ToLower() == field)
                        && ((fact.NormalizedValue != null && fact.NormalizedValue == text)
                            || (fact.NormalizedValue == null
                                && fact.TextValue != null
                                && fact.TextValue.ToLower() == text))));
                    break;

                case "not_contains" when !string.IsNullOrWhiteSpace(text):
                    products = products.Where(product => !product.Facts.Any(fact =>
                        !fact.IsSuperseded
                        && ((fact.AttributeDefinition != null && fact.AttributeDefinition.AttributeCode.ToLower() == field)
                            || fact.FactName.ToLower() == field)
                        && ((fact.NormalizedValue != null && fact.NormalizedValue.Contains(text))
                            || (fact.NormalizedValue == null
                                && fact.TextValue != null
                                && fact.TextValue.ToLower().Contains(text)))));
                    break;

                case "gte" when constraint.NumericValue is { } minimum:
                    products = products.Where(product => product.Facts.Any(fact =>
                        !fact.IsSuperseded
                        && ((fact.AttributeDefinition != null && fact.AttributeDefinition.AttributeCode.ToLower() == field)
                            || fact.FactName.ToLower() == field)
                        && fact.NumericValue != null
                        && fact.NumericValue >= minimum));
                    break;

                case "lte" when constraint.NumericValue is { } maximum:
                    products = products.Where(product => product.Facts.Any(fact =>
                        !fact.IsSuperseded
                        && ((fact.AttributeDefinition != null && fact.AttributeDefinition.AttributeCode.ToLower() == field)
                            || fact.FactName.ToLower() == field)
                        && fact.NumericValue != null
                        && fact.NumericValue <= maximum));
                    break;

                case "between" when constraint.NumericValue is { } low && constraint.MaxNumericValue is { } high:
                    products = products.Where(product => product.Facts.Any(fact =>
                        !fact.IsSuperseded
                        && ((fact.AttributeDefinition != null && fact.AttributeDefinition.AttributeCode.ToLower() == field)
                            || fact.FactName.ToLower() == field)
                        && fact.NumericValue != null
                        && fact.NumericValue >= low
                        && fact.NumericValue <= high));
                    break;

                case "equals" when constraint.NumericValue is { } exact:
                    products = products.Where(product => product.Facts.Any(fact =>
                        !fact.IsSuperseded
                        && ((fact.AttributeDefinition != null && fact.AttributeDefinition.AttributeCode.ToLower() == field)
                            || fact.FactName.ToLower() == field)
                        && fact.NumericValue == exact));
                    break;
            }
        }

        var total = await products.CountAsync(cancellationToken).ConfigureAwait(false);

        var rows = await products
            .Select(product => new
            {
                product.ProductId,
                product.Name,
                product.BrandReference,
                product.ModelNumber,
                product.ReferencePrice,
                product.CurrencyCode,
                CategoryCode = product.Category!.CategoryCode,
                CategoryName = product.Category!.Name,
                ReviewCount = product.Reviews.Count,
                ReviewAverage = product.Reviews.Select(review => (double?)review.Rating).Average()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Facts are loaded in their own query and grouped in memory. Projecting the fact collection
        // inside the row query made SQL Server request a ~200 MB memory grant for a few hundred rows
        // and wait on RESOURCE_SEMAPHORE for roughly 25 seconds on LocalDB.
        var rowIds = rows.Select(row => row.ProductId).ToList();

        var facts = await context.ProductFacts
            .AsNoTracking()
            .Where(fact => rowIds.Contains(fact.ProductId))
            .Select(fact => new
            {
                fact.ProductId,
                AttributeCode = fact.AttributeDefinition != null
                    ? fact.AttributeDefinition.AttributeCode
                    : fact.FactName,
                DisplayName = fact.AttributeDefinition != null
                    ? fact.AttributeDefinition.DisplayName
                    : fact.FactName,
                UnitCode = fact.AttributeDefinition != null
                    ? fact.AttributeDefinition.UnitCode
                    : null,
                fact.NumericValue,
                fact.TextValue,
                fact.VerificationStatusCode,
                fact.ConfidenceLevelCode,
                IsComparable = fact.AttributeDefinition != null
                    && fact.AttributeDefinition.IsComparable,
                fact.IsSuperseded
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var factsByProduct = facts
            .GroupBy(fact => fact.ProductId)
            .ToDictionary(group => group.Key, group => group.ToList());

        var ranked = rows
            .Select(row =>
            {
                var productFacts = factsByProduct.GetValueOrDefault(row.ProductId) ?? [];

                var comparableFacts = productFacts
                    .Where(fact => fact.IsComparable)
                    .Select(fact => new FactRow(
                        fact.AttributeCode,
                        fact.DisplayName,
                        fact.UnitCode,
                        fact.NumericValue,
                        fact.TextValue,
                        fact.VerificationStatusCode,
                        fact.ConfidenceLevelCode))
                    .ToList();

                var rankingFacts = productFacts
                    .Where(fact => !fact.IsSuperseded
                        && (fact.TextValue != null || fact.NumericValue != null))
                    .Select(fact => new RankingFactRow(
                        fact.AttributeCode,
                        fact.DisplayName,
                        fact.NumericValue,
                        fact.TextValue))
                    .ToList();

                return Rank(row.ProductId, row.Name, row.BrandReference, row.ModelNumber, row.ReferencePrice, row.CurrencyCode,
                    row.CategoryCode, row.CategoryName, comparableFacts, rankingFacts, row.ReviewCount, row.ReviewAverage, requirements);
            })
            .ToList();

        var sorted = (query.Sort ?? "relevance").ToLowerInvariant() switch
        {
            "price" or "price_asc" => ranked.OrderBy(item => item.Product.ReferencePrice ?? decimal.MaxValue),
            "price_desc" => ranked.OrderByDescending(item => item.Product.ReferencePrice ?? decimal.MinValue),
            "name" => ranked.OrderBy(item => item.Product.Name, StringComparer.OrdinalIgnoreCase),
            "rating" => ranked.OrderByDescending(item => item.Product.Reviews.AverageRating ?? 0),
            _ => ranked.OrderByDescending(item => item.MatchScore).ThenBy(item => item.Product.ReferencePrice ?? decimal.MaxValue)
        };

        var items = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        // Images are loaded for the page only. Joining this collection into the main catalogue
        // query multiplies rows by facts × images and made large catalogues needlessly slow.
        var pageIds = items.Select(item => item.Product.ProductId).ToList();
        var images = await context.ProductImages
            .AsNoTracking()
            .Where(image => pageIds.Contains(image.ProductId))
            .OrderBy(image => image.ProductId)
            .ThenBy(image => image.DisplayOrder)
            .Select(image => new
            {
                image.ProductId,
                image.ProductImageId,
                image.ImageUrl,
                image.AltText,
                image.Caption,
                image.SourceReference,
                image.LicenseCode,
                image.IsIllustrative
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var imagesByProduct = images
            .GroupBy(image => image.ProductId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(image => new ProductImageSummary(
                    image.ProductImageId,
                    image.ImageUrl,
                    image.AltText,
                    image.Caption,
                    image.SourceReference,
                    image.LicenseCode,
                    image.IsIllustrative)).ToList());

        var withImages = items
            .Select(item => item with
            {
                Product = item.Product with
                {
                    Images = imagesByProduct.GetValueOrDefault(item.Product.ProductId) ?? []
                }
            })
            .ToList();

        return new PagedResult<RankedProduct>(withImages, total, page, pageSize);
    }

    public async Task<ProductDetail?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await WithTruthIncludes(context.Products.AsNoTracking())
            .Include(item => item.Category)
            .Include(item => item.Reviews)
            .Include(item => item.Images)
            // Facts, evidence links, reviews, and images are independent collections. Loading them
            // in one statement multiplies rows and makes a single-product page take tens of seconds;
            // split queries keep product detail within the page's request budget.
            .AsSplitQuery()
            .FirstOrDefaultAsync(item => item.ProductId == productId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return null;
        }

        var conflicts = await LoadConflictsAsync(productId, cancellationToken).ConfigureAwait(false);

        var facts = product.Facts
            .Where(fact => !fact.IsSuperseded)
            .OrderBy(fact => fact.AttributeDefinition?.DisplayOrder ?? int.MaxValue)
            .ThenBy(fact => fact.FactName, StringComparer.Ordinal)
            .Select(fact => ToProvenance(fact, conflicts))
            .ToList();

        var specifications = product.Facts
            .Where(fact => !fact.IsSuperseded && fact.AttributeDefinition is { IsComparable: true })
            .OrderBy(fact => fact.AttributeDefinition!.DisplayOrder)
            .Select(fact => new SpecValue(
                fact.AttributeDefinition!.AttributeCode,
                fact.AttributeDefinition.DisplayName,
                FormatValue(fact.NumericValue, fact.TextValue),
                fact.AttributeDefinition.UnitCode,
                fact.VerificationStatusCode,
                fact.ConfidenceLevelCode,
                IsDemo(fact)))
            .ToList();

        var conflicting = conflicts
            .Select(conflict => product.Facts.FirstOrDefault(fact =>
                fact.ProductFactId == conflict.OtherFactId))
            .Where(fact => fact is not null)
            .Select(fact => ToProvenance(fact!, conflicts))
            .ToList();

        return new ProductDetail(
            product.ProductId,
            product.Name,
            product.BrandReference,
            product.ModelNumber,
            product.Category!.CategoryCode,
            product.Category.Name,
            product.Description,
            product.ReferencePrice,
            product.CurrencyCode,
            specifications,
            facts,
            conflicting,
            conflicts,
            new ReviewSummary(
                product.Reviews.Count,
                product.Reviews.Count == 0 ? null : Math.Round(product.Reviews.Average(review => review.Rating), 2)),
            ToImageSummaries(product.Images),
            product.Category is null
                ? null
                : new CategoryCapabilities(
                    product.Category.SupportsCompatibility,
                    product.Category.SupportsConditionGrading,
                    product.Category.SupportsSerialEvidence,
                    product.Category.SupportsExpiryOrShelfLife,
                    product.Category.SupportsEditionOrFormat,
                    product.Category.SupportsResale));
    }

    public async Task<ProductTruthContract?> GetTruthAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await WithTruthIncludes(context.Products.AsNoTracking())
            .AsSplitQuery()
            .FirstOrDefaultAsync(item => item.ProductId == productId, cancellationToken)
            .ConfigureAwait(false);

        if (product is null)
        {
            return null;
        }

        var conflicts = await LoadConflictsAsync(productId, cancellationToken).ConfigureAwait(false);
        var facts = product.Facts
            .OrderByDescending(fact => fact.RecordedAt)
            .Select(fact => ToProvenance(fact, conflicts))
            .ToList();

        var allDemo = facts.Count > 0 && facts.All(fact => fact.IsDemoData);

        return new ProductTruthContract(
            product.ProductId,
            product.Name,
            allDemo
                ? "Every fact for this product comes from the TechWise demo dataset. It is sample data, not verified product truth."
                : "Facts carry their own producer, verification status, and confidence. Missing or unknown data is never presented as confirmed.",
            facts,
            conflicts);
    }

    private IQueryable<Product> PublishedProducts(string? categoryCode)
    {
        var query = context.Products
            .AsNoTracking()
            .Where(product => product.StatusCode == ProductStatusCodeCodes.Published);

        if (!string.IsNullOrWhiteSpace(categoryCode))
        {
            query = query.Where(product => product.Category!.CategoryCode == categoryCode);
        }

        return query;
    }

    /// <summary>
    /// The single typed-filter execution path: price, brand, free text, the legacy named electronics
    /// fields, and generic attribute constraints. Every value is parameterized; no SQL text is built
    /// by concatenation. Multiple values for the same attribute are OR-ed while different attributes
    /// are AND-ed.
    /// </summary>
    private IQueryable<Product> ApplyStructuredFilters(
        IQueryable<Product> products,
        StructuredRequirements? requirements,
        string? excludeAttributeCode = null)
    {
        if (requirements is null)
        {
            return products;
        }

        var brands = requirements.Brands
            .Select(brand => brand.Trim())
            .Where(brand => brand.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (brands.Count > 0)
        {
            var exactBrands = brands.Select(brand => brand.ToLowerInvariant()).ToList();
            products = products.Where(product =>
                product.BrandReference != null
                && exactBrands.Contains(product.BrandReference.ToLower()));
        }
        else if (!string.IsNullOrWhiteSpace(requirements.Brand))
        {
            var brand = requirements.Brand.Trim();
            products = products.Where(product => EF.Functions.Like(product.BrandReference, $"%{brand}%"));
        }

        // Free-text catalogue filter used by the compare picker. It is deliberately a simple,
        // parameterized contains match over stored identity fields; AI text interpretation stays
        // in the search endpoint and never changes what this filter means.
        if (!string.IsNullOrWhiteSpace(requirements.QueryText))
        {
            var text = requirements.QueryText.Trim();
            var pattern = $"%{text}%";
            products = products.Where(product =>
                EF.Functions.Like(product.Name, pattern)
                || EF.Functions.Like(product.BrandReference, pattern)
                || EF.Functions.Like(product.ModelNumber, pattern));
        }

        // A currency filter narrows to products that recorded that currency; it never converts a
        // price. The controller normalises and validates the code before it reaches this point.
        if (!string.IsNullOrWhiteSpace(requirements.CurrencyCode))
        {
            var currency = requirements.CurrencyCode.Trim().ToUpperInvariant();
            products = products.Where(product => product.CurrencyCode.ToUpper() == currency);
        }

        if (requirements.MinPrice is { } minPrice)
        {
            products = products.Where(product => product.ReferencePrice >= minPrice);
        }

        if (requirements.MaxPrice is { } maxPrice)
        {
            products = products.Where(product => product.ReferencePrice <= maxPrice);
        }

        // Named electronics fields remain supported for the AI and legacy paths; the generic
        // attribute constraint list below covers every other category.
        products = ApplyNumericConstraint(products, "ram_gb", requirements.MinRamGb, null);
        products = ApplyNumericConstraint(products, "storage_gb", requirements.MinStorageGb, null);
        products = ApplyNumericConstraint(products, "gpu_tier", requirements.MinGpuTier, null);
        products = ApplyNumericConstraint(products, "resolution_width", requirements.MinResolutionWidth, null);
        products = ApplyNumericConstraint(products, "refresh_hz", requirements.MinRefreshHz, null);
        products = ApplyNumericConstraint(products, "battery_wh", requirements.MinBatteryWh, null);
        products = ApplyNumericConstraint(products, "weight_kg", null, requirements.MaxWeightKg);

        if (requirements.RequiresNoiseCancelling == true)
        {
            products = products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == "noise_cancelling"
                && (fact.BooleanValue == true
                    || fact.NormalizedValue == "true"
                    || fact.TextValue == "true")));
        }

        foreach (var group in requirements.AttributeConstraints
                     .Where(constraint => !string.Equals(
                         constraint.AttributeCode,
                         excludeAttributeCode,
                         StringComparison.OrdinalIgnoreCase))
                     .GroupBy(constraint => constraint.AttributeCode, StringComparer.OrdinalIgnoreCase))
        {
            products = ApplyAttributeGroup(products, group);
        }

        return products;
    }

    /// <summary>
    /// Applies one attribute's constraints as an OR across its values: any selected enum value,
    /// either boolean, or the union of the numeric ranges. Different attributes are combined with
    /// AND by the caller.
    /// </summary>
    private static IQueryable<Product> ApplyAttributeGroup(
        IQueryable<Product> products,
        IGrouping<string, AttributeConstraint> group)
    {
        var code = group.Key;

        var booleans = group
            .Where(constraint => constraint.BooleanValue is not null)
            .Select(constraint => constraint.BooleanValue!.Value)
            .Distinct()
            .ToList();

        if (booleans.Count > 0)
        {
            var literals = booleans.Select(value => value ? "true" : "false").ToList();
            return products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == code
                && ((fact.BooleanValue != null && booleans.Contains(fact.BooleanValue.Value))
                    || (fact.NormalizedValue != null && literals.Contains(fact.NormalizedValue))
                    || (fact.TextValue != null && literals.Contains(fact.TextValue.ToLower())))));
        }

        // An explicit eq is an exact match (the enum / multi-select case). Several values are an
        // IN-list, which is the SQL translation of OR within one attribute.
        var exact = group
            .Where(constraint => !string.IsNullOrWhiteSpace(constraint.TextValue)
                && string.Equals(constraint.Operator, "eq", StringComparison.OrdinalIgnoreCase))
            .Select(constraint => constraint.TextValue!.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (exact.Count > 0)
        {
            return products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == code
                && ((fact.NormalizedValue != null && exact.Contains(fact.NormalizedValue))
                    || (fact.NormalizedValue == null
                        && fact.TextValue != null
                        && exact.Contains(fact.TextValue.ToLower())))));
        }

        // A text box sends one contains term. Multiple free-text terms for the same attribute are not
        // produced by the UI; the first is applied rather than silently AND-ing them.
        var contains = group
            .Where(constraint => !string.IsNullOrWhiteSpace(constraint.TextValue))
            .Select(constraint => constraint.TextValue!.Trim().ToLowerInvariant())
            .FirstOrDefault();

        if (contains is not null)
        {
            var pattern = $"%{contains}%";
            return products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == code
                && ((fact.NormalizedValue != null
                        && EF.Functions.Like(fact.NormalizedValue, pattern))
                    || (fact.NormalizedValue == null
                        && fact.TextValue != null
                        && EF.Functions.Like(fact.TextValue.ToLower(), pattern)))));
        }

        // Explicit operators are applied one by one and AND-ed. This is what keeps `RAM > 8` from
        // being flattened into an inclusive minimum when a group also contains another bound.
        var explicitOperators = group
            .Where(constraint => !string.IsNullOrWhiteSpace(constraint.Operator))
            .Where(constraint => constraint.MinValue is not null || constraint.MaxValue is not null)
            .Where(constraint => constraint.Operator!.ToLowerInvariant() is "gt" or "gte" or "lt" or "lte" or "eq")
            .ToList();

        if (explicitOperators.Count > 0)
        {
            foreach (var constraint in explicitOperators)
            {
                products = ApplyNumericConstraint(
                    products,
                    code,
                    constraint.MinValue,
                    constraint.MaxValue,
                    constraint.Operator);
            }

            return products;
        }

        var minimums = group
            .Where(constraint => constraint.MinValue is not null)
            .Select(constraint => constraint.MinValue!.Value)
            .ToList();
        var maximums = group
            .Where(constraint => constraint.MaxValue is not null)
            .Select(constraint => constraint.MaxValue!.Value)
            .ToList();

        decimal? minimum = minimums.Count > 0 ? minimums.Min() : null;
        decimal? maximum = maximums.Count > 0 ? maximums.Max() : null;

        return ApplyNumericConstraint(products, code, minimum, maximum);
    }

    private async Task<IReadOnlyList<AttributeSchema>> LoadAttributeSchemaAsync(
        string categoryCode,
        CancellationToken cancellationToken)
    {
        return await context.AttributeDefinitions
            .AsNoTracking()
            .Where(definition => definition.PrimaryCategory != null
                && definition.PrimaryCategory.CategoryCode == categoryCode)
            .OrderBy(definition => definition.DisplayOrder)
            .ThenBy(definition => definition.DisplayName)
            .Select(definition => new AttributeSchema(
                definition.AttributeDefinitionId,
                definition.AttributeCode,
                definition.DisplayName,
                definition.ValueTypeCode,
                definition.FacetTypeCode,
                definition.IsFilterable,
                definition.UnitCode,
                definition.DisplayOrder,
                definition.AllowedValues
                    .OrderBy(value => value.DisplayOrder)
                    .Select(value => value.AllowedValueCode)
                    .ToList()))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private static IQueryable<Product> ApplyNumericConstraint(
        IQueryable<Product> products,
        string attributeCode,
        decimal? minimum,
        decimal? maximum,
        string? @operator = null)
    {
        if (minimum is null && maximum is null)
        {
            return products;
        }

        var op = @operator?.Trim().ToLowerInvariant();

        // Strict operators are translated into the exact SQL comparison the shopper selected.
        // `gt`/`gte`/`lt`/`lte`/`eq` use the single bound in `minimum`; `between` and the legacy
        // null operator keep the inclusive min/max contract so old links do not change meaning.
        return op switch
        {
            "gt" => products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == attributeCode
                && fact.NumericValue != null
                && fact.NumericValue > minimum)),

            "gte" => products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == attributeCode
                && fact.NumericValue != null
                && fact.NumericValue >= minimum)),

            "lt" => products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == attributeCode
                && fact.NumericValue != null
                && fact.NumericValue < minimum)),

            "lte" => products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == attributeCode
                && fact.NumericValue != null
                && fact.NumericValue <= minimum)),

            "eq" => products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == attributeCode
                && fact.NumericValue != null
                && fact.NumericValue == minimum)),

            _ => products.Where(product => product.Facts.Any(fact =>
                fact.AttributeDefinition != null
                && fact.AttributeDefinition.AttributeCode == attributeCode
                && (minimum == null || fact.NumericValue >= minimum)
                && (maximum == null || fact.NumericValue <= maximum)))
        };
    }

    private static RankedProduct Rank(
        Guid productId,
        string name,
        string brand,
        string model,
        decimal? price,
        string currency,
        string categoryCode,
        string categoryName,
        IReadOnlyList<FactRow> facts,
        IReadOnlyList<RankingFactRow> rankingFacts,
        int reviewCount,
        double? reviewAverage,
        StructuredRequirements requirements)
    {
        var specs = facts
            .Select(fact => new SpecValue(
                fact.AttributeCode,
                fact.DisplayName,
                FormatValue(fact.NumericValue, fact.TextValue),
                fact.UnitCode,
                fact.VerificationStatus,
                fact.Confidence,
                fact.VerificationStatus == VerificationStatusCodes.Unverified && fact.Confidence == ConfidenceLevelCodes.Unknown))
            .ToList();

        var reasons = new List<string>();
        double score = 0.5;

        decimal? Find(string code) =>
            facts.FirstOrDefault(fact => string.Equals(fact.AttributeCode, code, StringComparison.Ordinal))?.NumericValue;

        if (requirements.MinGpuTier is { } gpu && Find("gpu_tier") is { } gpuValue)
        {
            reasons.Add($"GPU tier {gpuValue:0} meets the minimum {gpu:0}");
            score += 0.15 + (double)Math.Min(1m, gpuValue / 5000m) * 0.1;
        }

        if (requirements.MinRamGb is { } ram && Find("ram_gb") is { } ramValue)
        {
            reasons.Add($"{ramValue:0} GB RAM meets the minimum {ram:0} GB");
            score += 0.1 + (double)Math.Min(1m, ramValue / 32m) * 0.1;
        }

        if (requirements.MinResolutionWidth is { } resolution && Find("resolution_width") is { } resolutionValue)
        {
            reasons.Add($"Display width {resolutionValue:0} px meets the minimum {resolution:0} px");
            score += 0.1;
        }

        if (requirements.MinStorageGb is { } storage && Find("storage_gb") is { } storageValue)
        {
            reasons.Add($"{storageValue:0} GB storage meets the minimum {storage:0} GB");
            score += 0.05;
        }

        if (requirements.MaxPrice is { } maxPrice && price is { } actualPrice)
        {
            var headroom = (double)Math.Clamp((maxPrice - actualPrice) / maxPrice, 0m, 1m);
            score += headroom * 0.15;
            reasons.Add($"Priced {actualPrice:0} {currency}, within the {maxPrice:0} {currency} budget");
        }
        else if (price is { } listedPrice)
        {
            // No budget given: cheaper options of the same capability rank slightly higher.
            score += (double)Math.Clamp(1m - listedPrice / 100000m, 0m, 1m) * 0.1;
        }

        if (requirements.RequiresNoiseCancelling == true
            && facts.Any(fact => fact.AttributeCode == "noise_cancelling" && fact.TextValue == "true"))
        {
            reasons.Add("Has active noise cancelling");
            score += 0.1;
        }

        // Soft preferences never remove a product; they only add a bounded relevance bonus.
        foreach (var preference in requirements.SoftPreferences)
        {
            var field = preference.Field.Trim();
            var matching = rankingFacts
                .Where(fact => string.Equals(fact.AttributeCode, field, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fact.FactName, field, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matching.Count == 0)
            {
                continue;
            }

            var fieldLabel = matching[0].AttributeCode;

            if (!string.IsNullOrWhiteSpace(preference.TextValue))
            {
                var text = preference.TextValue.Trim();

                var hit = matching.Any(fact => fact.TextValue is not null
                    && fact.TextValue.Contains(text, StringComparison.OrdinalIgnoreCase));

                if (hit)
                {
                    score += (double)Math.Min(0.12m, preference.Weight * 0.12m);
                    reasons.Add($"Matches your preference for {fieldLabel}: {text}");
                }
            }
            else if (preference.NumericValue is { } target)
            {
                var values = matching
                    .Where(fact => fact.NumericValue is not null)
                    .Select(fact => fact.NumericValue!.Value)
                    .ToList();

                if (values.Count > 0)
                {
                    var hit = preference.Operator switch
                    {
                        "gte" => values.Any(value => value >= target),
                        "lte" => values.Any(value => value <= target),
                        "between" => values.Any(value => value >= target
                            && (preference.MaxNumericValue is null || value <= preference.MaxNumericValue)),
                        "equals" => values.Any(value => value == target),
                        _ => false
                    };

                    if (hit)
                    {
                        score += (double)Math.Min(0.12m, preference.Weight * 0.12m);
                        reasons.Add($"Fits your preference for {fieldLabel}");
                    }
                }
            }
        }

        // Keywords are broad relevance terms. They only add a small bonus and never remove a match.
        if (requirements.Keywords.Count > 0)
        {
            var haystack = string.Join(
                ' ',
                new[] { name, brand, model, categoryName }
                    .Concat(rankingFacts.Select(fact => fact.TextValue ?? fact.NumericValue?.ToString("0.####")))
                    .Where(value => !string.IsNullOrWhiteSpace(value)));

            var matchedKeywords = requirements.Keywords
                .Where(keyword => haystack.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                .Take(4)
                .ToList();

            if (matchedKeywords.Count > 0)
            {
                score += Math.Min(0.08, matchedKeywords.Count * 0.02);
                reasons.Add($"Matches search term{(matchedKeywords.Count == 1 ? string.Empty : "s")}: {string.Join(", ", matchedKeywords)}");
            }
        }

        if (reasons.Count == 0)
        {
            reasons.Add("Published catalogue entry matching the selected filters");
        }

        var summary = new ProductSummary(
            productId,
            name,
            brand,
            model,
            categoryCode,
            categoryName,
            price,
            currency,
            specs.Take(6).ToList(),
            new ReviewSummary(reviewCount, reviewAverage is null ? null : Math.Round(reviewAverage.Value, 2)),
            []);

        return new RankedProduct(summary, Math.Round(score, 4), reasons)
        {
            EvidenceSpecs = specs.Take(24).ToList()
        };
    }

    private static IQueryable<Product> WithTruthIncludes(IQueryable<Product> query) =>
        query
            .Include(item => item.Facts).ThenInclude(fact => fact.AttributeDefinition)
            .Include(item => item.Facts).ThenInclude(fact => fact.PrimarySource)
            .Include(item => item.Facts).ThenInclude(fact => fact.EvidenceLinks)
                .ThenInclude(link => link.EvidenceSubmission).ThenInclude(submission => submission!.Items)
            .Include(item => item.Facts).ThenInclude(fact => fact.EvidenceLinks)
                .ThenInclude(link => link.EvidenceSubmission).ThenInclude(submission => submission!.Assessments);

    private async Task<IReadOnlyList<FactConflictSummary>> LoadConflictsAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var conflicts = await context.InformationConflicts
            .AsNoTracking()
            .Include(conflict => conflict.ProductFactA).ThenInclude(fact => fact!.PrimarySource)
            .Include(conflict => conflict.ProductFactB).ThenInclude(fact => fact!.PrimarySource)
            .Where(conflict => conflict.ProductFactA!.ProductId == productId
                               || conflict.ProductFactB!.ProductId == productId)
            .OrderByDescending(conflict => conflict.DetectedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return conflicts.Select(conflict => ToConflictSummary(conflict, productId)).ToList();
    }

    private static FactProvenance ToProvenance(ProductFact fact, IReadOnlyList<FactConflictSummary> conflicts) => new(
        fact.ProductFactId,
        fact.FactName,
        fact.AttributeDefinition?.DisplayName,
        FormatValue(fact.NumericValue, fact.TextValue, fact.BooleanValue),
        fact.ProducerTypeCode,
        fact.VerificationStatusCode,
        fact.ConfidenceLevelCode,
        fact.PrimarySource?.SourceReference,
        fact.PrimarySource?.PublisherName,
        fact.IsUnsourced,
        IsDemo(fact),
        fact.EvidenceLinks
            .SelectMany(link => link.EvidenceSubmission?.Items ?? [])
            .Select(item => new FactEvidenceSummary(
                item.EvidenceSubmissionId,
                item.EvidenceItemId,
                item.EvidenceTypeCode,
                item.FileName,
                item.StorageReference,
                item.UploadedAt,
                ReviewStatusFor(item)))
            .OrderBy(item => item.SubmittedAt)
            .ToList(),
        conflicts.Where(conflict => conflict.ProductFactId == fact.ProductFactId).ToList());

    private static string ReviewStatusFor(EvidenceItem item)
    {
        var assessment = item.EvidenceSubmission?.Assessments
            .Where(value => !value.IsSuperseded)
            .OrderByDescending(value => value.AssessedAt)
            .FirstOrDefault();

        return assessment?.OutcomeCode ?? item.EvidenceSubmission?.ReviewStatusCode ?? "Submitted";
    }

    private static FactConflictSummary ToConflictSummary(InformationConflict conflict, Guid productId)
    {
        var subjectIsA = conflict.ProductFactA?.ProductId == productId;
        var other = subjectIsA ? conflict.ProductFactB : conflict.ProductFactA;

        return new FactConflictSummary(
            conflict.InformationConflictId,
            subjectIsA ? conflict.ProductFactAId : conflict.ProductFactBId,
            other?.ProductFactId ?? Guid.Empty,
            other?.FactName ?? string.Empty,
            other is null ? null : FormatValue(other.NumericValue, other.TextValue, other.BooleanValue),
            other?.PrimarySource?.SourceReference,
            conflict.Description,
            conflict.ResolutionStatusCode,
            conflict.DetectedAt);
    }

    private static bool IsDemo(ProductFact fact) =>
        string.Equals(fact.PrimarySource?.SourceTypeCode, DemoSourceType, StringComparison.Ordinal);

    private static IReadOnlyList<ProductImageSummary> ToImageSummaries(IEnumerable<ProductImage> images) =>
        images
            .OrderBy(image => image.DisplayOrder)
            .Select(image => new ProductImageSummary(
                image.ProductImageId,
                image.ImageUrl,
                image.AltText,
                image.Caption,
                image.SourceReference,
                image.LicenseCode,
                image.IsIllustrative))
            .ToList();

    private static string? FormatValue(decimal? numeric, string? text, bool? boolean = null) =>
        numeric is not null
            ? numeric.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
            : text ?? boolean?.ToString().ToLowerInvariant();

    private sealed record AttributeSchema(
        Guid Id,
        string Code,
        string DisplayName,
        string ValueTypeCode,
        string FacetTypeCode,
        bool IsFilterable,
        string? UnitCode,
        int DisplayOrder,
        IReadOnlyList<string> AllowedValues);

    private sealed record FactRow(
        string AttributeCode,
        string DisplayName,
        string? UnitCode,
        decimal? NumericValue,
        string? TextValue,
        string VerificationStatus,
        string Confidence);

    private sealed record RankingFactRow(
        string AttributeCode,
        string FactName,
        decimal? NumericValue,
        string? TextValue);
}
