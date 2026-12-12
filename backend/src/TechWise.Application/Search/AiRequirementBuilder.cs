using TechWise.Application.Catalog;

namespace TechWise.Application.Search;

/// <summary>
/// Maps a strictly validated provider plan onto the exact same <see cref="StructuredRequirements"/>
/// the deterministic parser produces. Normalized attributes become typed
/// <see cref="AttributeConstraint"/> values executed by the Phase 4 filter path; only fields that
/// exist exclusively as raw imported facts fall back to <see cref="FactConstraint"/>.
/// </summary>
public static class AiRequirementBuilder
{
    public static StructuredRequirements Build(ValidatedAiSearch plan, CatalogueSchema schema)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(schema);

        var fields = ResolveFields(plan.CategoryCode, schema);
        var attributeConstraints = new List<AttributeConstraint>();
        var factConstraints = new List<FactConstraint>();

        foreach (var criterion in plan.HardFilters)
        {
            var field = ResolveField(fields, criterion.Field);

            if (field?.AttributeCode is { Length: > 0 } code)
            {
                attributeConstraints.Add(ToAttributeConstraint(code, field, criterion));
            }
            else
            {
                factConstraints.Add(new FactConstraint(
                    criterion.Field,
                    criterion.Operator,
                    criterion.TextValue,
                    criterion.Value,
                    criterion.MaxValue));
            }
        }

        return new StructuredRequirements
        {
            CategoryCode = plan.CategoryCode,
            Brand = plan.Brand,
            MinPrice = plan.MinPrice,
            MaxPrice = plan.MaxPrice,
            AttributeConstraints = attributeConstraints,
            FactConstraints = factConstraints,
            SoftPreferences = plan.SoftPreferences
                .Select(criterion => new FactPreference(
                    criterion.Field,
                    criterion.Operator,
                    criterion.TextValue,
                    criterion.Value,
                    criterion.MaxValue,
                    criterion.Weight <= 0 ? 0.5m : (decimal)criterion.Weight,
                    criterion.Reason))
                .ToList(),
            Keywords = plan.Keywords
        };
    }

    private static IReadOnlyList<CatalogueField> ResolveFields(string? categoryCode, CatalogueSchema schema)
    {
        if (string.IsNullOrWhiteSpace(categoryCode))
        {
            return schema.Categories.SelectMany(category => category.Fields).ToList();
        }

        return schema.Categories
            .FirstOrDefault(category => string.Equals(category.Code, categoryCode, StringComparison.OrdinalIgnoreCase))
            ?.Fields ?? [];
    }

    private static CatalogueField? ResolveField(IReadOnlyList<CatalogueField> fields, string field) =>
        fields.FirstOrDefault(candidate =>
            string.Equals(candidate.AttributeCode, field, StringComparison.OrdinalIgnoreCase)
            || string.Equals(candidate.Name, field, StringComparison.OrdinalIgnoreCase));

    private static AttributeConstraint ToAttributeConstraint(
        string code,
        CatalogueField field,
        AiSearchCriterion criterion)
    {
        if (string.Equals(field.Kind, "number", StringComparison.OrdinalIgnoreCase))
        {
            // The validator stores the proposed number in Value for every numeric operator. The
            // operator decides whether that number is a floor, a ceiling or both.
            var value = criterion.Value;

            return criterion.Operator switch
            {
                "gt" => new AttributeConstraint(code, value, null, null, IsInferred: false, Operator: "gt"),
                "gte" => new AttributeConstraint(code, value, null, null, IsInferred: false, Operator: "gte"),
                "lt" => new AttributeConstraint(code, value, null, null, IsInferred: false, Operator: "lt"),
                "lte" => new AttributeConstraint(code, value, null, null, IsInferred: false, Operator: "lte"),
                "between" => new AttributeConstraint(code, value, criterion.MaxValue, null, IsInferred: false, Operator: "between"),
                "equals" => new AttributeConstraint(code, value, value, null, IsInferred: false, Operator: "eq"),
                _ => new AttributeConstraint(code, value, null, null, IsInferred: false, Operator: "gte")
            };
        }

        if (string.Equals(field.Kind, "boolean", StringComparison.OrdinalIgnoreCase))
        {
            var flag = bool.TryParse(criterion.TextValue, out var parsed) ? parsed : (bool?)null;
            return new AttributeConstraint(code, null, null, flag, IsInferred: false);
        }

        // Enums are exact; text fields are the substring match the validator already normalised to.
        var isExact = string.Equals(criterion.Operator, "equals", StringComparison.OrdinalIgnoreCase)
            || string.Equals(field.Kind, "enum", StringComparison.OrdinalIgnoreCase);

        return new AttributeConstraint(
            code,
            null,
            null,
            null,
            IsInferred: false,
            TextValue: criterion.TextValue,
            Operator: isExact ? "eq" : criterion.Operator);
    }
}
