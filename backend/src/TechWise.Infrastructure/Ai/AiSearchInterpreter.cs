using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Search;

namespace TechWise.Infrastructure.Ai;

/// <summary>
/// Turns a shopper sentence into a candidate search plan using the configured chat model. The
/// model receives only the schema for every category (including empty categories), never the
/// database or a set of results. Its proposal is validated strictly by
/// <see cref="AiSearchIntentValidator"/> before any query runs.
/// </summary>
public sealed class AiSearchInterpreter(
    IAiInterpretationService ai,
    ILogger<AiSearchInterpreter> logger) : IAiSearchInterpreter
{
    private const string SystemPrompt =
        "You are the requirement interpreter for a product catalogue search. Analyse the shopper's sentence and return JSON only, no prose. " +
        "Use ONLY the supplied categories, brands and fields. Never invent a category, brand, attribute, product, specification or price. " +
        "The catalogue includes categories with zero products; they are valid targets. " +
        "Return exactly this shape: " +
        "{\"category\":string|null,\"text\":string|null,\"brand\":string|null,\"minPrice\":number|null,\"maxPrice\":number|null,\"sort\":string|null," +
        "\"filters\":[{\"attributeKey\":string,\"operator\":string,\"values\":[string]|null,\"value\":string|number|null,\"maxValue\":number|null,\"reason\":string}]," +
        "\"softPreferences\":[{\"attributeKey\":string,\"operator\":string,\"values\":[string]|null,\"value\":string|number|null,\"maxValue\":number|null,\"weight\":number,\"reason\":string}]," +
        "\"keywords\":[string],\"explanation\":string,\"confidence\":number}. " +
        "Rules: " +
        "1. category must be an exact category name or code from the schema, or null. brand must be an exact supplied brand, or null. " +
        "2. attributeKey must exactly match a field's attributeKey (preferred) or its name. Only use a field with filterable=true for a hard filter. " +
        "3. A hard filter is a constraint the shopper clearly requires: a format, a material, an explicit number, a brand or a budget. " +
        "4. A vague quality such as \"good sound quality\", \"comfortable\" or \"premium feel\" is a soft preference, never a hard filter. " +
        "5. Put budgets in minPrice/maxPrice, never in filters. Use the supplied currency for context; do not convert currencies. " +
        "6. For enum fields use operator \"in\" with a values array of exact allowedValues. For free text use \"contains\" with value. " +
        "7. For number fields use gte, lte or between (with value and maxValue). Never use contains on a number. " +
        "8. For boolean fields use equals with value true or false. " +
        "9. When the shopper says wired or wireless, use the field whose samples contain the word Wired or Wireless (often Type) with contains. " +
        "10. If the catalogue does not record an attribute, put the term in keywords and do not invent a field. " +
        "11. Do not turn a vague quality into a numeric threshold. " +
        "12. keywords are 3 to 8 short terms that may appear in a product name, description or recorded fact. " +
        "13. explanation is one sentence describing the interpreted intent. confidence is between 0 and 1. " +
        "Your entire reply must start with { and end with }. Do not explain your reasoning, do not repeat the shape, and do not use markdown fences.";

    private readonly IAiInterpretationService _ai = ai ?? throw new ArgumentNullException(nameof(ai));
    private readonly ILogger<AiSearchInterpreter> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public bool IsConfigured => _ai.IsConfigured;

    public string ProviderName => _ai.ProviderName;

    public string ModelName => _ai.ModelName;

    public async Task<AiSearchIntent?> InterpretAsync(
        string text,
        CatalogueSchema schema,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(text) || schema.Categories.Count == 0)
        {
            return null;
        }

        var payload = JsonSerializer.Serialize(new
        {
            query = text,
            catalogue = new
            {
                categories = schema.Categories.Select(category => new
                {
                    code = category.Code,
                    name = category.Name,
                    aliases = category.Aliases ?? [],
                    productCount = category.ProductCount,
                    capabilities = category.Capabilities ?? [],
                    currencies = category.Currencies ?? [],
                    fields = category.Fields.Select(field => new
                    {
                        attributeKey = field.AttributeCode,
                        name = field.Name,
                        dataType = field.Kind,
                        unit = field.Unit,
                        range = field.Range,
                        samples = field.Samples,
                        allowedValues = field.AllowedValues ?? [],
                        facetType = field.FacetType,
                        filterable = field.IsFilterable
                    })
                }),
                brands = schema.Brands,
                currencies = schema.Categories
                    .SelectMany(category => category.Currencies ?? [])
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(code => code)
                    .ToList()
            }
        });

        // The schema payload grows with the number of declared categories and fields. Log its size
        // so a prompt-limit rejection can be distinguished from a malformed provider reply.
        _logger.LogDebug(
            "AI search prompt payload is {PayloadLength} chars (system prompt {SystemLength}).",
            payload.Length,
            SystemPrompt.Length);

        var content = await _ai.CompleteAsync(
                SystemPrompt,
                payload,
                cancellationToken,
                maxTokens: 3200,
                temperature: 0.1)
            .ConfigureAwait(false);

        if (content is null)
        {
            return null;
        }

        var intent = Parse(content, ProviderName);

        if (intent is null)
        {
            // The raw model text is never logged: it can contain the shopper's sentence.
            _logger.LogDebug(
                "AI search interpreter returned unparseable content ({ContentLength} chars).",
                content.Length);
        }

        return intent;
    }

    private static AiSearchIntent? Parse(string content, string providerLabel)
    {
        try
        {
            using var document = JsonDocument.Parse(
                AiJsonExtractor.Extract(
                    content,
                    "category",
                    "filters",
                    "hardFilters",
                    "softPreferences",
                    "keywords",
                    "summary",
                    "explanation"));
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var hardFilters = ReadCriteria(root, "filters");

            if (hardFilters.Count == 0)
            {
                hardFilters = ReadCriteria(root, "hardFilters");
            }

            return new AiSearchIntent(
                ReadString(root, "category"),
                ReadString(root, "brand"),
                ReadDecimal(root, "minPrice"),
                ReadDecimal(root, "maxPrice"),
                hardFilters,
                ReadCriteria(root, "softPreferences"),
                ReadStrings(root, "keywords"),
                ReadString(root, "summary") ?? ReadString(root, "explanation") ?? string.Empty,
                ReadDouble(root, "confidence"),
                providerLabel);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static IReadOnlyList<AiSearchCriterion> ReadCriteria(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var criteria = new List<AiSearchCriterion>();

        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var field = ReadString(item, "attributeKey") ?? ReadString(item, "field");
            var op = ReadString(item, "operator");

            if (string.IsNullOrWhiteSpace(field) || string.IsNullOrWhiteSpace(op))
            {
                continue;
            }

            var weight = ReadDouble(item, "weight") ?? 0.5;
            var reason = ReadString(item, "reason") ?? string.Empty;
            var values = ReadValues(item);

            if (values.Count > 0)
            {
                // The suggested strict shape carries multiple enum values in one criterion. Expand
                // it at the boundary so validation still handles one typed constraint per value.
                foreach (var raw in values)
                {
                    if (decimal.TryParse(
                            raw.Replace(",", string.Empty, StringComparison.Ordinal),
                            NumberStyles.Number,
                            CultureInfo.InvariantCulture,
                            out var number))
                    {
                        criteria.Add(new AiSearchCriterion(
                            field,
                            "between",
                            null,
                            number,
                            number,
                            weight,
                            reason));
                    }
                    else
                    {
                        criteria.Add(new AiSearchCriterion(
                            field,
                            "equals",
                            raw,
                            null,
                            null,
                            weight,
                            reason));
                    }
                }

                continue;
            }

            criteria.Add(new AiSearchCriterion(
                field,
                op,
                ReadString(item, "value"),
                ReadDecimal(item, "value"),
                ReadDecimal(item, "maxValue"),
                weight,
                reason));
        }

        return criteria;
    }

    private static IReadOnlyList<string> ReadValues(JsonElement item)
    {
        if (!item.TryGetProperty("values", out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return element.EnumerateArray()
            .Select(value => value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null
            })
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!.Trim())
            .ToList();
    }

    private static IReadOnlyList<string> ReadStrings(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return element.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!.Trim())
            .ToList();
    }

    private static string? ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private static decimal? ReadDecimal(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && decimal.TryParse(
                value.GetString()?.Replace(",", string.Empty, StringComparison.Ordinal),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static double? ReadDouble(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var parsed)
            ? parsed
            : null;
    }
}
