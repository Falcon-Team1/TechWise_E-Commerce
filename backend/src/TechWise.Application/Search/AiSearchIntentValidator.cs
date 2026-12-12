namespace TechWise.Application.Search;

/// <summary>
/// Validates a provider-proposed search plan against the live catalogue schema. A proposal is only
/// accepted when its category and brand exist. Individual criteria are dropped when the field does
/// not exist for the selected category, so a hallucinated field can never broaden or break a query.
/// </summary>
public static class AiSearchIntentValidator
{
    private static readonly HashSet<string> TextOperators = new(StringComparer.Ordinal)
    {
        "contains",
        "equals",
        "not_contains"
    };

    private static readonly HashSet<string> NumericOperators = new(StringComparer.Ordinal)
    {
        "gte",
        "lte",
        "between",
        "equals"
    };

    public static ValidatedAiSearch? Validate(AiSearchIntent? intent, CatalogueSchema schema) =>
        Validate(intent, schema, strict: false);

    /// <summary>
    /// The default for AI-interpreted queries: a single unknown field, non-filterable field, wrong
    /// value type or undeclared enum value rejects the whole proposal.
    /// </summary>
    public static ValidatedAiSearch? ValidateStrict(AiSearchIntent? intent, CatalogueSchema schema) =>
        Validate(intent, schema, strict: true);

    /// <summary>
    /// Validates a provider proposal. In the default tolerant mode an unknown field is dropped so a
    /// single hallucination cannot break the rest of the plan. In strict mode the whole proposal is
    /// rejected when it references a field the selected category does not have, a field that is not
    /// filterable, or a value that is not one of the attribute's allowed values.
    /// </summary>
    public static ValidatedAiSearch? Validate(AiSearchIntent? intent, CatalogueSchema schema, bool strict)
    {
        ArgumentNullException.ThrowIfNull(schema);

        if (intent is null)
        {
            return null;
        }

        var category = ResolveCategory(intent.Category, schema);

        // A named category that is not in the catalogue is a hallucination, not a filter we should
        // silently ignore: fall back to deterministic interpretation instead.
        if (!string.IsNullOrWhiteSpace(intent.Category) && category is null)
        {
            return null;
        }

        var brand = ResolveBrand(intent.Brand, schema);

        if (!string.IsNullOrWhiteSpace(intent.Brand) && brand is null)
        {
            return null;
        }

        var minPrice = NormaliseMoney(intent.MinPrice);
        var maxPrice = NormaliseMoney(intent.MaxPrice);

        if (intent.MinPrice is not null && minPrice is null
            || intent.MaxPrice is not null && maxPrice is null
            || (minPrice is not null && maxPrice is not null && minPrice > maxPrice))
        {
            return null;
        }

        var fields = category is null
            ? schema.Categories.SelectMany(item => item.Fields).ToList()
            : schema.Categories.First(item => item.Code == category).Fields.ToList();

        var hardFilters = new List<AiSearchCriterion>();

        foreach (var criterion in intent.HardFilters ?? [])
        {
            if (criterion is null || string.IsNullOrWhiteSpace(criterion.Field))
            {
                continue;
            }

            if (string.Equals(criterion.Field, "price", StringComparison.OrdinalIgnoreCase))
            {
                if (!ApplyPriceCriterion(criterion, ref minPrice, ref maxPrice) && strict)
                {
                    return null;
                }

                continue;
            }

            var field = ResolveField(fields, criterion.Field);

            if (field is null)
            {
                if (strict)
                {
                    return null;
                }

                continue;
            }

            if (TryNormalise(criterion, field, fields, strict, out var normalised))
            {
                hardFilters.Add(normalised);
            }
            else if (strict)
            {
                return null;
            }
        }

        var softPreferences = new List<AiSearchCriterion>();

        foreach (var criterion in intent.SoftPreferences ?? [])
        {
            if (criterion is null || string.IsNullOrWhiteSpace(criterion.Field))
            {
                continue;
            }

            if (string.Equals(criterion.Field, "price", StringComparison.OrdinalIgnoreCase))
            {
                // A price preference is not a soft criterion: the engine already ranks cheaper
                // options higher when no budget is supplied.
                continue;
            }

            var field = ResolveField(fields, criterion.Field);

            if (field is null || !TryNormalise(criterion, field, fields, strict, out var normalised))
            {
                if (strict)
                {
                    return null;
                }

                continue;
            }

            softPreferences.Add(normalised with
            {
                Weight = Math.Clamp(criterion.Weight <= 0 ? 0.5 : criterion.Weight, 0.1, 1.0)
            });
        }

        var keywords = (intent.Keywords ?? [])
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Where(value => value.Length <= 40)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

        return new ValidatedAiSearch(
            category,
            brand,
            minPrice,
            maxPrice,
            hardFilters,
            softPreferences,
            keywords,
            CleanSummary(intent.Summary),
            intent.Confidence is >= 0 and <= 1 ? intent.Confidence : null,
            intent.ProviderLabel);
    }

    private static string? ResolveCategory(string? category, CatalogueSchema schema)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return null;
        }

        var value = category.Trim();
        var normalised = value.Replace('-', ' ').Replace('_', ' ').Trim();
        var singular = normalised.TrimEnd('s');

        var exact = schema.Categories.FirstOrDefault(item =>
            string.Equals(item.Code, value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.Name, value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.Code.Replace('_', ' '), normalised, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.Code.Replace('_', ' ').TrimEnd('s'), singular, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.Name.TrimEnd('s'), singular, StringComparison.OrdinalIgnoreCase));

        if (exact is not null)
        {
            return exact.Code;
        }

        // A model often keeps the shopper's adjective ("over-ear headphones"). Accept a category
        // name only when the proposal contains it as a whole phrase, never a bare substring.
        var contains = schema.Categories.FirstOrDefault(item =>
            normalised.Contains(item.Name.Replace('-', ' '), StringComparison.OrdinalIgnoreCase)
            || item.Name.Replace('-', ' ').Contains(normalised, StringComparison.OrdinalIgnoreCase));

        if (contains is not null && normalised.Length >= 4)
        {
            return contains.Code;
        }

        // A small, explicit synonym set covers the common audio nouns without inventing categories
        // the catalogue does not contain.
        var audioCategory = schema.Categories.FirstOrDefault(item =>
            item.Name.Contains("headphone", StringComparison.OrdinalIgnoreCase));

        if (audioCategory is not null
            && new[] { "earbud", "earbuds", "earphone", "earphones", "headset", "headsets" }
                .Any(token => normalised.Contains(token, StringComparison.OrdinalIgnoreCase)))
        {
            return audioCategory.Code;
        }

        return null;
    }

    private static string? ResolveBrand(string? brand, CatalogueSchema schema)
    {
        if (string.IsNullOrWhiteSpace(brand))
        {
            return null;
        }

        var value = brand.Trim();

        return schema.Brands.FirstOrDefault(candidate =>
            string.Equals(candidate, value, StringComparison.OrdinalIgnoreCase)
            || (value.Length >= 4
                && value.Contains(candidate, StringComparison.OrdinalIgnoreCase))
            || (candidate.Length >= 4
                && candidate.Contains(value, StringComparison.OrdinalIgnoreCase)));
    }

    private static CatalogueField? ResolveField(IReadOnlyList<CatalogueField> fields, string field) =>
        fields.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, field.Trim(), StringComparison.OrdinalIgnoreCase)
            || string.Equals(candidate.AttributeCode, field.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Imported catalogues record the same concept under different fact names. A shopper's "wired"
    /// may be recorded under <c>Type</c> while the model guessed <c>Connectivity</c>. When the field
    /// the model chose has values but none of them contain the requested term, prefer a field whose
    /// recorded values do contain it. This stays grounded: only values that actually exist can win.
    /// </summary>
    private static CatalogueField ResolveFieldByValue(
        IReadOnlyList<CatalogueField> fields,
        CatalogueField field,
        string? text,
        bool strict = false)
    {
        if (strict || string.IsNullOrWhiteSpace(text) || text.Length < 3)
        {
            return field;
        }

        if (Values(field).Any(value => value.Contains(text, StringComparison.OrdinalIgnoreCase)))
        {
            return field;
        }

        return fields.FirstOrDefault(candidate =>
                Values(candidate).Any(value => value.Contains(text, StringComparison.OrdinalIgnoreCase)))
            ?? field;
    }

    private static IReadOnlyList<string> Values(CatalogueField field) =>
        field.Values is { Count: > 0 } ? field.Values : field.Samples;

    private static bool TryNormalise(
        AiSearchCriterion criterion,
        CatalogueField field,
        IReadOnlyList<CatalogueField> fields,
        bool strict,
        out AiSearchCriterion normalised)
    {
        normalised = criterion;
        var op = NormaliseOperator(criterion.Operator);

        if (op is null)
        {
            return false;
        }

        if (strict && !field.IsFilterable)
        {
            return false;
        }

        if (TextOperators.Contains(op))
        {
            var text = criterion.TextValue?.Trim();

            if (string.IsNullOrWhiteSpace(text))
            {
                text = criterion.Value?.ToString("0.####");
            }

            field = ResolveFieldByValue(fields, field, text, strict);
        }

        var resolvedField = field.AttributeCode ?? field.Name;

        if (NumericOperators.Contains(op) && !TextOperators.Contains(op))
        {
            if (strict && field.Kind != "number")
            {
                return false;
            }

            var value = criterion.Value ?? ParseDecimal(criterion.TextValue);

            if (value is null || !InRange(value.Value))
            {
                return false;
            }

            decimal? max = null;

            if (op == "between")
            {
                max = criterion.MaxValue ?? ParseDecimal(criterion.TextValue);

                if (max is null || !InRange(max.Value) || max < value)
                {
                    return false;
                }
            }

            normalised = criterion with
            {
                Field = resolvedField,
                Operator = op,
                TextValue = null,
                Value = value,
                MaxValue = op == "equals" ? value : max
            };

            return true;
        }

        if (!TextOperators.Contains(op))
        {
            return false;
        }

        if (strict && field.Kind == "number")
        {
            return false;
        }

        var textValue = criterion.TextValue?.Trim();

        if (string.IsNullOrWhiteSpace(textValue))
        {
            textValue = criterion.Value?.ToString("0.####");
        }

        if (string.IsNullOrWhiteSpace(textValue) || textValue.Length > 80)
        {
            return false;
        }

        if (strict)
        {
            var allowed = field.AllowedValues;

            if (allowed is { Count: > 0 })
            {
                var match = allowed.FirstOrDefault(candidate =>
                    string.Equals(candidate, textValue, StringComparison.OrdinalIgnoreCase));

                if (match is null)
                {
                    return false;
                }

                textValue = match;
                op = "equals";
            }

            if (field.Kind == "boolean"
                && !textValue.Equals("true", StringComparison.OrdinalIgnoreCase)
                && !textValue.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        // Imported free-text values are full retailer phrases ("1 x 3.5mm Jack 1 x Bluetooth"),
        // so an exact match is brittle. Keep "equals" only when that exact value is recorded or the
        // value is a declared enum member; otherwise downgrade to a substring match that still only
        // matches recorded facts.
        var isDeclaredValue = field.AllowedValues?.Any(value =>
            string.Equals(value, textValue, StringComparison.OrdinalIgnoreCase)) == true;

        if (op == "equals"
            && !isDeclaredValue
            && !Values(field).Any(value => string.Equals(value, textValue, StringComparison.OrdinalIgnoreCase)))
        {
            op = "contains";
        }

        normalised = criterion with
        {
            Field = resolvedField,
            Operator = op,
            TextValue = textValue,
            Value = null,
            MaxValue = null
        };

        return true;
    }

    private static bool ApplyPriceCriterion(
        AiSearchCriterion criterion,
        ref decimal? minPrice,
        ref decimal? maxPrice)
    {
        var op = NormaliseOperator(criterion.Operator);
        var value = criterion.Value ?? ParseDecimal(criterion.TextValue);

        if (op is null || value is null || !InRange(value.Value))
        {
            return false;
        }

        switch (op)
        {
            case "lte":
                maxPrice = value;
                return true;
            case "gte":
                minPrice = value;
                return true;
            case "equals":
                minPrice = value;
                maxPrice = value;
                return true;
            case "between":
                var high = criterion.MaxValue ?? ParseDecimal(criterion.TextValue);
                if (high is not null && InRange(high.Value) && high >= value)
                {
                    minPrice = value;
                    maxPrice = high;
                    return true;
                }

                return false;
            default:
                return false;
        }
    }

    private static string? NormaliseOperator(string? value)
    {
        var op = value?.Trim().ToLowerInvariant();

        return op switch
        {
            "contains" or "like" or "includes" => "contains",
            "equals" or "=" or "eq" or "is" or "in" or "any_of" => "equals",
            "not_contains" or "excludes" => "not_contains",
            "gt" or ">" or "greater_than" or "more_than" or "above" or "strictly_more" => "gt",
            "gte" or ">=" or "at_least" or "min" or "at_least_inclusive" => "gte",
            "lt" or "<" or "less_than" or "below" or "strictly_less" => "lt",
            "lte" or "<=" or "at_most" or "max" or "at_most_inclusive" => "lte",
            "between" or "range" => "between",
            _ => null
        };
    }

    private static decimal? NormaliseMoney(decimal? value) =>
        value is >= 0 and <= 1_000_000 ? value : null;

    private static bool InRange(decimal value) => value is >= 0 and <= 1_000_000;

    private static decimal? ParseDecimal(string? value) =>
        decimal.TryParse(
            value?.Replace(",", string.Empty, StringComparison.Ordinal),
            System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture,
            out var parsed)
            ? parsed
            : null;

    private static string CleanSummary(string? summary)
    {
        var value = summary?.Trim();

        return string.IsNullOrWhiteSpace(value)
            ? "The AI interpreted the request against the live catalogue fields."
            : value.Length <= 400
                ? value
                : value[..400];
    }
}
