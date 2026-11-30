using Microsoft.EntityFrameworkCore;
using TechWise.Application.Catalog;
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
                category.Products.Count(product => product.StatusCode == ProductStatusCodeCodes.Published)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<FacetDefinition>> GetFacetsAsync(
        string categoryCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(categoryCode))
        {
            return [];
        }

        var rows = await context.ProductFacts
            .AsNoTracking()
            .Where(fact => fact.AttributeDefinition != null
                && fact.AttributeDefinition.PrimaryCategory != null
                && fact.AttributeDefinition.PrimaryCategory.CategoryCode == categoryCode
                && fact.Product != null
                && fact.Product.StatusCode == ProductStatusCodeCodes.Published)
            .Select(fact => new FacetRow(
                fact.AttributeDefinition!.AttributeCode,
                fact.AttributeDefinition.DisplayName,
                fact.AttributeDefinition.UnitCode,
                fact.AttributeDefinition.DisplayOrder,
                fact.NumericValue,
                fact.TextValue))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .GroupBy(row => row.AttributeCode, StringComparer.Ordinal)
            .Select(group =>
            {
                var first = group.First();
                var numeric = group.Where(row => row.NumericValue is not null).Select(row => row.NumericValue!.Value).ToList();
                var text = group.Where(row => !string.IsNullOrWhiteSpace(row.TextValue))
                    .Select(row => row.TextValue!.Trim())
                    .ToList();
                var distinctText = text.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var isBoolean = numeric.Count == 0
                    && distinctText.Count > 0
                    && distinctText.All(value => value.Equals("true", StringComparison.OrdinalIgnoreCase)
                        || value.Equals("false", StringComparison.OrdinalIgnoreCase));

                var kind = numeric.Count > 0 ? "number" : isBoolean ? "boolean" : "text";

                IReadOnlyList<FacetValue> values = kind == "number"
                    ? Array.Empty<FacetValue>()
                    : text
                        .GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
                        .Select(valueGroup => new FacetValue(valueGroup.Key, valueGroup.Count()))
                        .OrderByDescending(value => value.Count)
                        .ThenBy(value => value.Value, StringComparer.OrdinalIgnoreCase)
                        .Take(12)
                        .ToList();

                var distinctNumeric = numeric.Distinct().OrderBy(val => val).ToList();

                return new FacetDefinition(
                    group.Key,
                    first.DisplayName,
                    kind,
                    first.UnitCode,
                    numeric.Count > 0 ? numeric.Min() : null,
                    numeric.Count > 0 ? numeric.Max() : null,
                    values,
                    kind == "number" && distinctNumeric.Count > 0 ? distinctNumeric : null);
            })
            .OrderBy(facet => facet.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<CategoryFilterMetadata> GetFilterMetadataAsync(
        string categoryCode,
        CancellationToken cancellationToken = default)
    {
        var category = await context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CategoryCode == categoryCode, cancellationToken)
            .ConfigureAwait(false);

        var query = context.Products
            .AsNoTracking()
            .Where(p => p.StatusCode == ProductStatusCodeCodes.Published);

        if (!string.IsNullOrWhiteSpace(categoryCode))
        {
            query = query.Where(p => p.Category != null && p.Category.CategoryCode == categoryCode);
        }

        var productData = await query
            .Select(p => new { p.BrandReference, p.ReferencePrice })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var brands = productData
            .Select(p => p.BrandReference?.Trim())
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(b => b, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var prices = productData
            .Where(p => p.ReferencePrice is not null && p.ReferencePrice > 0)
            .Select(p => p.ReferencePrice!.Value)
            .Distinct()
            .OrderBy(price => price)
            .ToList();

        decimal? minPrice = prices.Count > 0 ? prices.Min() : null;
        decimal? maxPrice = prices.Count > 0 ? prices.Max() : null;

        var priceOptions = new List<decimal>();
        if (prices.Count > 0)
        {
            priceOptions = prices.Count <= 8
                ? prices
                : [
                    ..prices.Where((_, idx) => idx % Math.Max(1, prices.Count / 6) == 0),
                    prices.Last()
                ];
            priceOptions = priceOptions.Distinct().OrderBy(p => p).ToList();
        }

        var facets = await GetFacetsAsync(categoryCode ?? string.Empty, cancellationToken).ConfigureAwait(false);

        return new CategoryFilterMetadata(
            categoryCode ?? string.Empty,
            category?.Name ?? (string.IsNullOrWhiteSpace(categoryCode) ? "All Products" : categoryCode),
            brands,
            minPrice,
            maxPrice,
            priceOptions,
            facets);
    }

    public async Task<PagedResult<RankedProduct>> QueryAsync(ProductQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var requirements = query.Requirements;
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var products = context.Products
            .AsNoTracking()
            .Where(product => product.StatusCode == ProductStatusCodeCodes.Published);

        if (!string.IsNullOrWhiteSpace(requirements.CategoryCode))
        {
            products = products.Where(product =>
                product.Category!.CategoryCode == requirements.CategoryCode);
        }

        if (!string.IsNullOrWhiteSpace(requirements.Brand))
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

        if (requirements.MinPrice is { } minPrice)
        {
            products = products.Where(product => product.ReferencePrice >= minPrice);
        }

        if (requirements.MaxPrice is { } maxPrice)
        {
            products = products.Where(product => product.ReferencePrice <= maxPrice);
        }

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
                && fact.TextValue == "true"));
        }

        // Generic attribute constraints: category-agnostic filtering for any attribute code.
        var validAttributeRows = await context.AttributeDefinitions
            .AsNoTracking()
            .Include(definition => definition.PrimaryCategory)
            .Where(definition =>
                requirements.CategoryCode == null
                || definition.PrimaryCategory!.CategoryCode == requirements.CategoryCode)
            .Select(definition => definition.AttributeCode)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var validAttributeCodes = validAttributeRows.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var constraint in requirements.AttributeConstraints)
        {
            if (!validAttributeCodes.Contains(constraint.AttributeCode))
            {
                continue;
            }

            if (constraint.BooleanValue is { } boolTarget)
            {
                var target = boolTarget ? "true" : "false";
                var code = constraint.AttributeCode;
                products = products.Where(product => product.Facts.Any(fact =>
                    fact.AttributeDefinition != null
                    && fact.AttributeDefinition.AttributeCode == code
                    && ((fact.BooleanValue == boolTarget)
                        || (fact.TextValue != null && fact.TextValue.ToLower() == target))));
            }
            else if (!string.IsNullOrWhiteSpace(constraint.TextValue))
            {
                var code = constraint.AttributeCode;
                var textValue = constraint.TextValue.Trim();
                products = products.Where(product => product.Facts.Any(fact =>
                    fact.AttributeDefinition != null
                    && fact.AttributeDefinition.AttributeCode == code
                    && fact.TextValue != null
                    && EF.Functions.Like(fact.TextValue.ToLower(), $"%{textValue.ToLower()}%")));
            }
            else
            {
                products = ApplyNumericConstraint(products, constraint.AttributeCode, constraint.MinValue, constraint.MaxValue);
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
                Facts = product.Facts
                    .Where(fact => fact.AttributeDefinition != null && fact.AttributeDefinition.IsComparable)
                    .Select(fact => new FactRow(
                        fact.AttributeDefinition!.AttributeCode,
                        fact.AttributeDefinition!.DisplayName,
                        fact.AttributeDefinition!.UnitCode,
                        fact.NumericValue,
                        fact.TextValue,
                        fact.VerificationStatusCode,
                        fact.ConfidenceLevelCode))
                    .ToList(),
                ReviewCount = product.Reviews.Count,
                ReviewAverage = product.Reviews.Select(review => (double?)review.Rating).Average()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var ranked = rows
            .Select(row => Rank(row.ProductId, row.Name, row.BrandReference, row.ModelNumber, row.ReferencePrice, row.CurrencyCode,
                row.CategoryCode, row.CategoryName, row.Facts, row.ReviewCount, row.ReviewAverage, requirements))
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
            ToImageSummaries(product.Images));
    }

    public async Task<ProductTruthContract?> GetTruthAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await WithTruthIncludes(context.Products.AsNoTracking())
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

    private static IQueryable<Product> ApplyNumericConstraint(
        IQueryable<Product> products,
        string attributeCode,
        decimal? minimum,
        decimal? maximum)
    {
        if (minimum is null && maximum is null)
        {
            return products;
        }

        return products.Where(product => product.Facts.Any(fact =>
            fact.AttributeDefinition != null
            && fact.AttributeDefinition.AttributeCode == attributeCode
            && (minimum == null || fact.NumericValue >= minimum)
            && (maximum == null || fact.NumericValue <= maximum)));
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

        return new RankedProduct(summary, Math.Round(score, 4), reasons);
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

    private sealed record FacetRow(
        string AttributeCode,
        string DisplayName,
        string? UnitCode,
        int DisplayOrder,
        decimal? NumericValue,
        string? TextValue);

    private sealed record FactRow(
        string AttributeCode,
        string DisplayName,
        string? UnitCode,
        decimal? NumericValue,
        string? TextValue,
        string VerificationStatus,
        string Confidence);
}
