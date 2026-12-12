using Microsoft.EntityFrameworkCore;
using TechWise.Application.Search;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Search;

/// <summary>
/// Builds the compact schema the AI interpreter is allowed to reference. The schema comes from the
/// declared category/attribute model for ALL categories, including categories with no products, and
/// is enriched with raw imported fact names that were never mapped to a normalized attribute.
/// <para>
/// A fact linked to an <see cref="AttributeDefinition"/> trusts the definition's declared value type,
/// facet type, allowed values, and filterable flag. Only unlinked facts fall back to inferring a
/// type from the recorded values. The schema never invents a field the catalogue does not contain.
/// </para>
/// </summary>
public static class CatalogueSchemaBuilder
{
    private const int MaxFieldsPerCategory = 40;
    private const int MaxSamplesPerField = 4;
    private const int MaxSampleLength = 32;
    private const int MaxValuesPerField = 200;
    private const int MaxValueLength = 120;

    private static readonly Dictionary<string, string[]> CategoryAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["laptops"] = ["laptop", "notebook", "ultrabook"],
        ["smartphones"] = ["smartphone", "phone", "mobile"],
        ["tablets"] = ["tablet", "ipad"],
        ["monitors"] = ["monitor", "display", "screen"],
        ["headphones"] = ["headphone", "headset", "earbuds", "earphones"],
        ["washing_machines"] = ["washing machine", "washer", "laundry"],
        ["clothing"] = ["clothing", "clothes", "apparel", "fashion"],
        ["furniture"] = ["furniture", "sofa", "couch", "desk", "chair"],
        ["beauty"] = ["beauty", "cosmetics", "makeup", "skincare", "personal care"],
        ["books"] = ["book", "novel", "reading"],
        ["home_kitchen"] = ["home kitchen", "kitchen", "cookware", "appliance"],
        ["sports_outdoor"] = ["sports", "outdoor", "hiking", "camping", "fitness"]
    };

    public static async Task<CatalogueSchema> BuildAsync(
        TechWiseDbContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var brands = await context.Products
            .AsNoTracking()
            .Where(product => product.StatusCode == ProductStatusCodeCodes.Published)
            .Select(product => product.BrandReference)
            .Where(brand => brand != null && brand != string.Empty)
            .Distinct()
            .OrderBy(brand => brand)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var categories = await context.Categories
            .AsNoTracking()
            .OrderBy(category => category.DisplayOrder)
            .Select(category => new CategoryRow(
                category.CategoryCode,
                category.Name,
                category.SupportsCompatibility,
                category.SupportsConditionGrading,
                category.SupportsSerialEvidence,
                category.SupportsExpiryOrShelfLife,
                category.SupportsEditionOrFormat))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var definitions = await context.AttributeDefinitions
            .AsNoTracking()
            .Where(definition => definition.PrimaryCategory != null)
            .OrderBy(definition => definition.DisplayOrder)
            .ThenBy(definition => definition.DisplayName)
            .Select(definition => new DeclaredField(
                definition.PrimaryCategory!.CategoryCode,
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

        // Allowed values are already part of the declared schema above. Joining them again through
        // every fact multiplied the rows and requested a multi-megabyte sort grant that LocalDB could
        // not satisfy, so the prompt build waited on RESOURCE_SEMAPHORE for ~25 seconds. Reuse the
        // declared values and keep the fact projection free of nested collections.
        var allowedValuesByField = definitions
            .Where(definition => definition.AllowedValues.Count > 0)
            .GroupBy(definition => $"{definition.CategoryCode}|{definition.Code}", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.First().AllowedValues,
                StringComparer.OrdinalIgnoreCase);

        var rows = await context.Products
            .AsNoTracking()
            .Where(product => product.StatusCode == ProductStatusCodeCodes.Published)
            .Select(product => new
            {
                CategoryCode = product.Category != null ? product.Category.CategoryCode : "uncategorised",
                product.CurrencyCode,
                Facts = product.Facts
                    .Where(fact => !fact.IsSuperseded
                        && (fact.TextValue != null || fact.NumericValue != null || fact.BooleanValue != null))
                    .Select(fact => new
                    {
                        fact.FactName,
                        fact.TextValue,
                        fact.NumericValue,
                        fact.BooleanValue,
                        AttributeCode = fact.AttributeDefinition != null
                            ? fact.AttributeDefinition.AttributeCode
                            : null,
                        DisplayName = fact.AttributeDefinition != null
                            ? fact.AttributeDefinition.DisplayName
                            : null,
                        UnitCode = fact.AttributeDefinition != null
                            ? fact.AttributeDefinition.UnitCode
                            : null,
                        ValueTypeCode = fact.AttributeDefinition != null
                            ? fact.AttributeDefinition.ValueTypeCode
                            : null,
                        FacetTypeCode = fact.AttributeDefinition != null
                            ? fact.AttributeDefinition.FacetTypeCode
                            : null,
                        IsFilterable = fact.AttributeDefinition != null
                            && fact.AttributeDefinition.IsFilterable
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var observedByCategory = rows
            .GroupBy(row => row.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<CatalogueField>)BuildFields(group
                    .SelectMany(row => row.Facts.Select(fact => (row.CategoryCode, Fact: fact)))
                    .Select(entry => new FieldFact(
                        entry.Fact.FactName,
                        entry.Fact.TextValue,
                        entry.Fact.NumericValue,
                        entry.Fact.BooleanValue,
                        entry.Fact.AttributeCode,
                        entry.Fact.DisplayName,
                        entry.Fact.UnitCode,
                        entry.Fact.ValueTypeCode,
                        entry.Fact.FacetTypeCode,
                        entry.Fact.IsFilterable,
                        entry.Fact.AttributeCode is not null
                            ? allowedValuesByField.GetValueOrDefault($"{entry.CategoryCode}|{entry.Fact.AttributeCode}")
                                ?? new List<string>()
                            : new List<string>()))
                    .ToList()),
                StringComparer.OrdinalIgnoreCase);

        var declaredByCategory = definitions
            .GroupBy(definition => definition.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<DeclaredField>)group.ToList(), StringComparer.OrdinalIgnoreCase);

        var currenciesByCategory = rows
            .GroupBy(row => row.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .Select(row => row.CurrencyCode)
                    .Where(code => !string.IsNullOrWhiteSpace(code))
                    .Select(code => code!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(code => code)
                    .ToList(),
                StringComparer.OrdinalIgnoreCase);

        var productCounts = rows
            .GroupBy(row => row.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

        var result = categories
            .Select(category => new CatalogueCategory(
                category.Code,
                category.Name,
                productCounts.GetValueOrDefault(category.Code),
                MergeFields(
                    declaredByCategory.GetValueOrDefault(category.Code) ?? [],
                    observedByCategory.GetValueOrDefault(category.Code) ?? []),
                CategoryAliases.GetValueOrDefault(category.Code) ?? [],
                BuildCapabilities(category),
                currenciesByCategory.GetValueOrDefault(category.Code) ?? []))
            .OrderByDescending(category => category.ProductCount)
            .ThenBy(category => category.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new CatalogueSchema(result, brands);
    }

    private static IReadOnlyList<string> BuildCapabilities(CategoryRow category)
    {
        var capabilities = new List<string>();

        if (category.SupportsCompatibility)
        {
            capabilities.Add("compatibility");
        }

        if (category.SupportsConditionGrading)
        {
            capabilities.Add("condition-grading");
        }

        if (category.SupportsSerialEvidence)
        {
            capabilities.Add("serial-evidence");
        }

        if (category.SupportsExpiryOrShelfLife)
        {
            capabilities.Add("expiry-or-shelf-life");
        }

        if (category.SupportsEditionOrFormat)
        {
            capabilities.Add("edition-or-format");
        }

        return capabilities;
    }

    private static IReadOnlyList<CatalogueField> MergeFields(
        IReadOnlyList<DeclaredField> declared,
        IReadOnlyList<CatalogueField> observed)
    {
        var merged = new List<CatalogueField>();
        var usedObserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var definition in declared.OrderBy(field => field.DisplayOrder))
        {
            var match = observed.FirstOrDefault(field =>
                field.AttributeCode is not null
                && string.Equals(field.AttributeCode, definition.Code, StringComparison.OrdinalIgnoreCase));

            var kind = KindOf(definition.ValueTypeCode);
            var allowedValues = definition.AllowedValues.Count > 0 ? definition.AllowedValues : match?.AllowedValues;

            if (match is not null)
            {
                usedObserved.Add(definition.Code);
                merged.Add(match with
                {
                    Kind = kind,
                    Unit = definition.Unit ?? match.Unit,
                    AllowedValues = allowedValues,
                    FacetType = string.IsNullOrWhiteSpace(definition.FacetTypeCode)
                        ? match.FacetType
                        : definition.FacetTypeCode,
                    IsFilterable = definition.IsFilterable
                });
                continue;
            }

            merged.Add(new CatalogueField(
                definition.DisplayName,
                definition.Code,
                kind,
                definition.Unit,
                Range: null,
                Samples: [],
                Values: [],
                AllowedValues: allowedValues,
                FacetType: definition.FacetTypeCode,
                IsFilterable: definition.IsFilterable));
        }

        // Facts that exist in imported data but were never mapped to an AttributeDefinition stay
        // visible; the interpreter may reference them but they are not normalized attributes.
        foreach (var field in observed)
        {
            if (field.AttributeCode is not null && usedObserved.Contains(field.AttributeCode))
            {
                continue;
            }

            merged.Add(field);
        }

        return merged.Take(MaxFieldsPerCategory).ToList();
    }

    private static string KindOf(string? valueTypeCode) =>
        AttributeValueTypeCodes.Normalise(valueTypeCode) switch
        {
            AttributeValueTypeCodes.Number => "number",
            AttributeValueTypeCodes.Boolean => "boolean",
            AttributeValueTypeCodes.Enum => "enum",
            _ => "text"
        };

    private static IReadOnlyList<CatalogueField> BuildFields(IReadOnlyList<FieldFact> facts)
    {
        var fields = facts
            .GroupBy(
                fact => (string)(fact.AttributeCode ?? NormaliseName(fact.FactName)),
                StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var first = group.First();
                var textValues = group
                    .Select(fact => fact.TextValue?.Trim())
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var numericValues = group
                    .Select(fact => fact.NumericValue)
                    .Where(value => value is not null)
                    .Select(value => value!.Value)
                    .ToList();
                var booleans = group
                    .Select(fact => fact.BooleanValue)
                    .Where(value => value is not null)
                    .Select(value => value!.Value)
                    .ToList();

                var kind = ResolveKind(first, numericValues, booleans, textValues);

                var range = numericValues.Count == 0
                    ? null
                    : numericValues.Min() == numericValues.Max()
                        ? numericValues.Min().ToString("0.####")
                        : $"{numericValues.Min():0.####}-{numericValues.Max():0.####}";

                var samples = kind == "number"
                    ? (IReadOnlyList<string>)[]
                    : textValues
                        .Take(MaxSamplesPerField)
                        .Select(Shorten)
                        .ToList();

                var values = kind == "number"
                    ? (IReadOnlyList<string>)[]
                    : textValues
                        .Select(value => value.Length <= MaxValueLength ? value : value[..MaxValueLength])
                        .Take(MaxValuesPerField)
                        .ToList();

                var allowedValues = first.AllowedValues.Count > 0
                    ? (IReadOnlyList<string>)first.AllowedValues
                    : null;

                return new
                {
                    Frequency = group.Count(),
                    Field = new CatalogueField(
                        first.DisplayName ?? NormaliseName(first.FactName),
                        first.AttributeCode,
                        kind,
                        first.UnitCode,
                        range,
                        samples,
                        values,
                        allowedValues,
                        first.FacetTypeCode,
                        first.IsFilterable)
                };
            })
            .OrderByDescending(item => item.Frequency)
            .ThenBy(item => item.Field.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaxFieldsPerCategory)
            .Select(item => item.Field)
            .ToList();

        return fields;
    }

    private static string ResolveKind(
        FieldFact first,
        IReadOnlyList<decimal> numericValues,
        IReadOnlyList<bool> booleans,
        IReadOnlyList<string> textValues)
    {
        if (first.AttributeCode is not null && !string.IsNullOrWhiteSpace(first.ValueTypeCode))
        {
            return KindOf(first.ValueTypeCode);
        }

        if (numericValues.Count > 0)
        {
            return "number";
        }

        if (booleans.Count > 0)
        {
            return "boolean";
        }

        return textValues.Count > 0 && textValues.All(IsBooleanLiteral) ? "boolean" : "text";
    }

    private static string NormaliseName(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static string Shorten(string value) =>
        value.Length <= MaxSampleLength ? value : value[..MaxSampleLength];

    private static bool IsBooleanLiteral(string value) =>
        value.Equals("true", StringComparison.OrdinalIgnoreCase)
        || value.Equals("false", StringComparison.OrdinalIgnoreCase);

    private sealed record CategoryRow(
        string Code,
        string Name,
        bool SupportsCompatibility,
        bool SupportsConditionGrading,
        bool SupportsSerialEvidence,
        bool SupportsExpiryOrShelfLife,
        bool SupportsEditionOrFormat);

    private sealed record DeclaredField(
        string CategoryCode,
        string Code,
        string DisplayName,
        string? ValueTypeCode,
        string? FacetTypeCode,
        bool IsFilterable,
        string? Unit,
        int DisplayOrder,
        IReadOnlyList<string> AllowedValues);

    private sealed record FieldFact(
        string FactName,
        string? TextValue,
        decimal? NumericValue,
        bool? BooleanValue,
        string? AttributeCode,
        string? DisplayName,
        string? UnitCode,
        string? ValueTypeCode,
        string? FacetTypeCode,
        bool IsFilterable,
        IReadOnlyList<string> AllowedValues);
}
