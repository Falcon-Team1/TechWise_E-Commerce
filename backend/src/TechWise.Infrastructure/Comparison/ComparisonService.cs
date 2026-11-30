using TechWise.Application.Catalog;
using TechWise.Application.Compatibility;
using TechWise.Application.Comparison;

namespace TechWise.Infrastructure.Comparison;

/// <summary>
/// Builds the comparison matrix from catalog data. Attribute alignment is a union of recorded
/// attribute codes, so no specification is invented and a product that lacks a fact shows a gap.
/// </summary>
public sealed class ComparisonService(ICatalogService catalog, ICompatibilityService compatibility) : IComparisonService
{
    private const int MinimumProducts = 2;
    private const int MaximumProducts = 4;

    public async Task<ComparisonOutcome> CompareAsync(
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(productIds);

        var ids = productIds.Where(id => id != Guid.Empty).Distinct().ToList();

        if (ids.Count < MinimumProducts || ids.Count > MaximumProducts)
        {
            return new ComparisonOutcome(
                null,
                "invalid_product_count",
                null,
                $"Compare between {MinimumProducts} and {MaximumProducts} products.");
        }

        var details = new List<ProductDetail>();

        foreach (var id in ids)
        {
            var detail = await catalog.GetProductAsync(id, cancellationToken).ConfigureAwait(false);

            if (detail is null)
            {
                return new ComparisonOutcome(null, "product_not_found", id, "A compared product does not exist.");
            }

            details.Add(detail);
        }

        // A comparison matrix only has a clear meaning when every product belongs to the same
        // canonical category. Cross-category rows are not specifications of the same kind, so the
        // request is rejected instead of presenting a misleading table.
        var categoryCodes = details
            .Select(detail => detail.CategoryCode)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (categoryCodes.Count > 1)
        {
            return new ComparisonOutcome(
                null,
                "different_categories",
                null,
                "Compare products from the same category only. Remove products from other categories before comparing.");
        }

        var notices = new List<string>();

        var products = new List<ComparisonProduct>();

        foreach (var detail in details)
        {
            var verifiedCount = detail.Facts.Count(fact => fact.VerificationStatus == "Verified");
            var unsourcedCount = detail.Facts.Count(fact => fact.IsUnsourced);

            products.Add(new ComparisonProduct(
                detail.ProductId,
                detail.Name,
                detail.Brand,
                detail.ModelNumber,
                detail.CategoryCode,
                detail.CategoryName,
                detail.ReferencePrice,
                detail.CurrencyCode,
                detail.Reviews.Count,
                detail.Reviews.AverageRating,
                verifiedCount,
                unsourcedCount,
                detail.Facts.Any(fact => fact.IsDemoData),
                detail.Images));
        }

        var attributes = new List<ComparisonAttribute>
        {
            Row("Identity", "brand", "Brand", null, details.Select(detail => Cell(detail.Brand))),
            Row("Identity", "model", "Model", null, details.Select(detail => Cell(detail.ModelNumber))),
            Row("Identity", "category", "Category", null, details.Select(detail => Cell(detail.CategoryName))),
            Row(
                "Price",
                "reference_price",
                "Reference price",
                details[0].CurrencyCode,
                details.Select(detail => detail.ReferencePrice is null
                    ? Missing("No reference price recorded")
                    : Cell($"{detail.ReferencePrice:0} {detail.CurrencyCode}"))),
            Row(
                "Reviews",
                "reviews",
                "Owner reviews",
                null,
                details.Select(detail => Cell(detail.Reviews.Count == 1
                    ? "1 review"
                    : $"{detail.Reviews.Count} reviews")))
        };

        // Union of recorded specification codes, ordered by the first display name seen so the
        // matrix is stable for a given product set.
        var specificationCodes = new List<string>();

        foreach (var detail in details)
        {
            foreach (var spec in detail.Specifications)
            {
                if (!specificationCodes.Contains(spec.AttributeCode, StringComparer.Ordinal))
                {
                    specificationCodes.Add(spec.AttributeCode);
                }
            }
        }

        foreach (var code in specificationCodes)
        {
            var values = new List<ComparisonValue>();
            string? displayName = null;
            string? unit = null;

            foreach (var detail in details)
            {
                var spec = detail.Specifications.FirstOrDefault(item => item.AttributeCode == code);
                displayName ??= spec?.DisplayName;
                unit ??= spec?.Unit;

                values.Add(spec is null
                    ? Missing("Not recorded")
                    : new ComparisonValue(
                        string.IsNullOrWhiteSpace(spec.Value) ? null : $"{spec.Value}{(string.IsNullOrWhiteSpace(spec.Unit) ? string.Empty : $" {spec.Unit}")}",
                        spec.VerificationStatus,
                        string.IsNullOrWhiteSpace(spec.Value)));
            }

            attributes.Add(new ComparisonAttribute(
                "Specifications",
                code,
                displayName ?? code,
                unit,
                values,
                HasDifference(values)));
        }

        attributes.Add(Row(
            "Trust and provenance",
            "verified_facts",
            "Verified facts",
            null,
            details.Select(detail => Cell($"{detail.Facts.Count(fact => fact.VerificationStatus == "Verified")} of {detail.Facts.Count}"))));

        attributes.Add(Row(
            "Trust and provenance",
            "unsourced_facts",
            "Facts without a recorded source",
            null,
            details.Select(detail => Cell(detail.Facts.Count(fact => fact.IsUnsourced).ToString()))));

        attributes.Add(Row(
            "Trust and provenance",
            "demo_data",
            "Demonstration dataset",
            null,
            details.Select(detail => Cell(detail.Facts.Any(fact => fact.IsDemoData) ? "Yes" : "No"))));

        var compatibilityValues = new List<ComparisonValue>();

        foreach (var detail in details)
        {
            var assertions = await compatibility.GetAssertionsAsync(detail.ProductId, cancellationToken).ConfigureAwait(false);

            if (assertions.Count == 0)
            {
                compatibilityValues.Add(Missing("No compatibility assertion recorded (Unknown)"));
                continue;
            }

            var compatible = assertions.Count(item => item.Outcome == CompatibilityOutcomes.Compatible);
            var conditional = assertions.Count(item => item.Outcome == CompatibilityOutcomes.Conditional);
            var incompatible = assertions.Count(item => item.Outcome == CompatibilityOutcomes.Incompatible);

            compatibilityValues.Add(new ComparisonValue(
                $"{compatible} compatible · {conditional} conditional · {incompatible} incompatible",
                "Derived",
                false));
        }

        attributes.Add(new ComparisonAttribute(
            "Compatibility",
            "compatibility_assertions",
            "Recorded compatibility assertions",
            null,
            compatibilityValues,
            HasDifference(compatibilityValues)));

        if (products.Any(product => product.ContainsDemoData))
        {
            notices.Add("At least one compared product includes the labelled demonstration dataset.");
        }

        if (attributes.Any(row => row.Values.Any(value => value.IsMissing)))
        {
            notices.Add("A missing value means the fact is not recorded. It is not treated as zero or as support for an assumption.");
        }

        return new ComparisonOutcome(new ComparisonResult(products, attributes, notices), null, null, null);
    }

    private static ComparisonAttribute Row(
        string group,
        string code,
        string displayName,
        string? unit,
        IEnumerable<ComparisonValue> values)
    {
        var list = values.ToList();
        return new ComparisonAttribute(group, code, displayName, unit, list, HasDifference(list));
    }

    private static ComparisonValue Cell(string? value) =>
        new(value, "Derived", false);

    private static ComparisonValue Missing(string reason) =>
        new(reason, "Unknown", true);

    private static bool HasDifference(IReadOnlyList<ComparisonValue> values)
    {
        var distinct = values
            .Select(value => (value.DisplayValue ?? string.Empty).Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        return distinct > 1;
    }
}
