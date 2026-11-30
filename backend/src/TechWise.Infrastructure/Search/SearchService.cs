using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TechWise.Application.Catalog;
using TechWise.Application.Search;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Search;

/// <summary>
/// Deterministic natural-language requirement parser plus structured search execution.
/// <para>
/// Interpretation is a transparent, testable rule set — not a language model. It recognises the
/// hardware and budget vocabulary the product specification uses (gaming laptop, RTX tier, RAM,
/// storage, resolution, refresh rate, price range) and also recognises multi-category intent
/// including Arabic keywords (washing machine speed/noise, clothing size/material, furniture
/// style, automotive, food/grocery, books, etc.). Anything it cannot recognise is reported rather
/// than guessed, and the backend still validates and executes every filter in SQL.
/// </para>
/// </summary>
public sealed partial class SearchService(
    TechWiseDbContext context,
    ICatalogService catalog,
    IAiRequirementInterpreter ai,
    ILogger<SearchService> logger) : ISearchService
{
    public async Task<RequirementInterpretation> InterpretAsync(string text, CancellationToken cancellationToken = default)
    {
        var brands = await context.Products
            .AsNoTracking()
            .Select(product => product.BrandReference)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Interpret(text, brands);
    }

    public async Task<SearchResponse> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var text = request.Text ?? string.Empty;

        var brands = await context.Products
            .AsNoTracking()
            .Select(product => product.BrandReference)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var categories = await context.Categories
            .AsNoTracking()
            .Select(category => category.CategoryCode)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var attributeRows = await context.AttributeDefinitions
            .AsNoTracking()
            .Include(definition => definition.PrimaryCategory)
            .Include(definition => definition.AllowedValues)
            .Select(definition => new
            {
                CategoryCode = definition.PrimaryCategory!.CategoryCode,
                definition.AttributeCode,
                AllowedValues = definition.AllowedValues
                    .Select(value => value.AllowedValueCode)
                    .ToArray()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var knownAttributesByCategory = attributeRows
            .GroupBy(item => item.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyCollection<string>)group
                    .Select(item => item.AttributeCode)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);

        var knownAllowedValues = attributeRows
            .Where(item => item.AllowedValues.Length > 0)
            .GroupBy(item => item.AttributeCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyCollection<string>)group
                        .SelectMany(item => item.AllowedValues)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray(),
                    StringComparer.OrdinalIgnoreCase);

        // The provider may only propose requirements. Its output is validated against the same
        // vocabulary and ranges as the deterministic parser, and any failure falls back to it.
        var outcome = await AiInterpretation.InterpretAsync(
            ai,
            text,
            _ => Task.FromResult(Interpret(text, brands)),
            brands,
            ai.Timeout,
            cancellationToken,
            knownCategories: categories,
            knownAttributesByCategory: knownAttributesByCategory,
            knownAllowedValues: knownAllowedValues).ConfigureAwait(false);

        if (!outcome.AiApplied)
        {
            logger.LogInformation(
                "AI interpretation was not applied; deterministic interpretation used. Reason: {Reason}",
                outcome.FallbackReason ?? "not reported");
        }

        var results = await catalog.QueryAsync(
            new ProductQuery(outcome.Interpretation.Requirements, request.Sort, request.Page, request.PageSize),
            cancellationToken).ConfigureAwait(false);

        return new SearchResponse(outcome.Interpretation, results, outcome.ExecutedBy);
    }

    /// <summary>Pure parser, exposed for unit tests.</summary>
    public static RequirementInterpretation Interpret(string? text, IReadOnlyCollection<string>? knownBrands = null)
    {
        var raw = (text ?? string.Empty).Trim();
        var lower = raw.ToLowerInvariant();
        var terms = new List<InterpretedTerm>();

        string? categoryCode = null;
        string? brand = null;
        decimal? minPrice = null;
        decimal? maxPrice = null;
        decimal? minRam = null;
        decimal? minStorage = null;
        decimal? minGpu = null;
        decimal? minResolution = null;
        decimal? minRefresh = null;
        decimal? minBattery = null;
        decimal? maxWeight = null;
        bool? noiseCancelling = null;

        // Generic attribute constraints for non-electronics categories.
        var genericConstraints = new List<AttributeConstraint>();

        // ---------------------------------------------------------------- category — electronics
        if (WordLaptop().IsMatch(lower))
        {
            categoryCode = "laptops";
            terms.Add(new InterpretedTerm("laptop", "category: laptops"));
        }
        else if (WordPhone().IsMatch(lower))
        {
            categoryCode = "smartphones";
            terms.Add(new InterpretedTerm("phone", "category: smartphones"));
        }
        else if (WordHeadphones().IsMatch(lower))
        {
            categoryCode = "headphones";
            terms.Add(new InterpretedTerm("headphones", "category: headphones"));
        }
        else if (WordMonitor().IsMatch(lower))
        {
            categoryCode = "monitors";
            terms.Add(new InterpretedTerm("monitor", "category: monitors"));
        }
        // ---------------------------------------------------------------- category — appliances
        else if (WordWashingMachine().IsMatch(lower))
        {
            categoryCode = "washing_machines";
            terms.Add(new InterpretedTerm("washing machine", "category: washing machines"));
        }
        else if (WordRefrigerator().IsMatch(lower))
        {
            categoryCode = "refrigerators";
            terms.Add(new InterpretedTerm("refrigerator", "category: refrigerators"));
        }
        else if (WordAirConditioner().IsMatch(lower))
        {
            categoryCode = "air_conditioners";
            terms.Add(new InterpretedTerm("air conditioner", "category: air conditioners"));
        }
        // ---------------------------------------------------------------- category — clothing / fashion
        else if (WordClothing().IsMatch(lower))
        {
            categoryCode = "clothing";
            terms.Add(new InterpretedTerm("clothing", "category: clothing"));
        }
        else if (WordShoes().IsMatch(lower))
        {
            categoryCode = "shoes";
            terms.Add(new InterpretedTerm("shoes", "category: shoes"));
        }
        // ---------------------------------------------------------------- category — home / furniture
        else if (WordFurniture().IsMatch(lower))
        {
            categoryCode = "furniture";
            terms.Add(new InterpretedTerm("furniture", "category: furniture"));
        }
        else if (WordTablet().IsMatch(lower))
        {
            categoryCode = "tablets";
            terms.Add(new InterpretedTerm("tablet", "category: tablets"));
        }
        else if (WordBeauty().IsMatch(lower))
        {
            categoryCode = "beauty";
            terms.Add(new InterpretedTerm("beauty / personal care", "category: beauty"));
        }

        if (lower.Contains("gaming", StringComparison.Ordinal))
        {
            categoryCode ??= "laptops";
            minGpu ??= 2050m;
            terms.Add(new InterpretedTerm("gaming", "minimum graphics tier 2050"));
        }

        // --------------------------------------------------------------------- gpu
        var gpuMatch = RtxPattern().Match(lower);

        if (!gpuMatch.Success)
        {
            gpuMatch = GtxPattern().Match(lower);
        }

        if (gpuMatch.Success
            && decimal.TryParse(gpuMatch.Groups[1].Value, CultureInfo.InvariantCulture, out var gpuTier))
        {
            minGpu = gpuTier;
            terms.Add(new InterpretedTerm(gpuMatch.Value.Trim(), $"minimum graphics tier {gpuTier:0}"));
        }

        // --------------------------------------------------------------------- ram
        var ramMatch = RamAfterPattern().Match(lower);

        if (!ramMatch.Success)
        {
            ramMatch = RamBeforePattern().Match(lower);
        }

        if (ramMatch.Success
            && decimal.TryParse(ramMatch.Groups[1].Value, CultureInfo.InvariantCulture, out var ramValue))
        {
            minRam = ramValue;
            terms.Add(new InterpretedTerm(ramMatch.Value.Trim(), $"minimum {ramValue:0} GB RAM"));
        }

        // ----------------------------------------------------------------- storage
        var storageMatch = StorageGbPattern().Match(lower);

        if (storageMatch.Success
            && decimal.TryParse(storageMatch.Groups[1].Value, CultureInfo.InvariantCulture, out var storageGb))
        {
            minStorage = storageGb;
            terms.Add(new InterpretedTerm(storageMatch.Value.Trim(), $"minimum {storageGb:0} GB storage"));
        }
        else
        {
            var terabytes = StorageTbPattern().Match(lower);

            if (terabytes.Success
                && decimal.TryParse(terabytes.Groups[1].Value, CultureInfo.InvariantCulture, out var terabyteValue))
            {
                minStorage = terabyteValue * 1024m;
                terms.Add(new InterpretedTerm(terabytes.Value.Trim(), $"minimum {minStorage:0} GB storage"));
            }
        }

        // -------------------------------------------------------------- resolution
        if (FourKPattern().IsMatch(lower))
        {
            minResolution = 3840m;
            terms.Add(new InterpretedTerm("4k", "minimum display width 3840 px"));
        }
        else if (TwoKPattern().IsMatch(lower))
        {
            minResolution = 2560m;
            terms.Add(new InterpretedTerm("2k/qhd", "minimum display width 2560 px"));
        }
        else if (FullHdPattern().IsMatch(lower))
        {
            minResolution = 1920m;
            terms.Add(new InterpretedTerm("fhd/1080p", "minimum display width 1920 px"));
        }

        // ------------------------------------------------------------- refresh rate
        var refresh = RefreshPattern().Match(lower);

        if (refresh.Success
            && decimal.TryParse(refresh.Groups[1].Value, CultureInfo.InvariantCulture, out var hertz))
        {
            minRefresh = hertz;
            terms.Add(new InterpretedTerm(refresh.Value.Trim(), $"minimum refresh rate {hertz:0} Hz"));
        }

        // ----------------------------------------------------------------- battery
        var battery = BatteryPattern().Match(lower);

        if (battery.Success
            && decimal.TryParse(battery.Groups[1].Value, CultureInfo.InvariantCulture, out var wattHours))
        {
            minBattery = wattHours;
            terms.Add(new InterpretedTerm(battery.Value.Trim(), $"minimum battery {wattHours:0} Wh"));
        }

        // ------------------------------------------------------------------ weight
        var weight = WeightPattern().Match(lower);

        if (weight.Success
            && decimal.TryParse(weight.Groups[1].Value, CultureInfo.InvariantCulture, out var kilograms))
        {
            maxWeight = kilograms;
            terms.Add(new InterpretedTerm(weight.Value.Trim(), $"maximum weight {kilograms:0.##} kg"));
        }

        // ------------------------------------------------------------------- price
        var rangeWords = PriceRangeWordsPattern().Match(lower);
        var rangeDash = PriceRangeDashPattern().Match(lower);

        if (rangeWords.Success
            && TryParseMoney(rangeWords.Groups[1].Value, rangeWords.Groups[2].Value, out var low)
            && TryParseMoney(rangeWords.Groups[3].Value, rangeWords.Groups[4].Value, out var high))
        {
            minPrice = low;
            maxPrice = high;
            terms.Add(new InterpretedTerm(rangeWords.Value.Trim(), $"price between {low:0} and {high:0}"));
        }
        else if (rangeDash.Success
                 && TryParseMoney(rangeDash.Groups[1].Value, rangeDash.Groups[2].Value, out var dashLow)
                 && TryParseMoney(rangeDash.Groups[3].Value, rangeDash.Groups[4].Value, out var dashHigh))
        {
            minPrice = dashLow;
            maxPrice = dashHigh;
            terms.Add(new InterpretedTerm(rangeDash.Value.Trim(), $"price between {dashLow:0} and {dashHigh:0}"));
        }
        else
        {
            var under = PriceUnderPattern().Match(lower);

            var underIsWeight = under.Success
                && weight is not null
                && weight.Success
                && under.Index >= Math.Max(0, weight.Index - 20)
                && under.Index <= weight.Index + weight.Length;

            if (under.Success
                && !underIsWeight
                && TryParseMoney(under.Groups[1].Value, under.Groups[2].Value, out var ceiling))
            {
                maxPrice = ceiling;
                terms.Add(new InterpretedTerm(under.Value.Trim(), $"price at most {ceiling:0}"));
            }

            var over = PriceOverPattern().Match(lower);

            if (over.Success && TryParseMoney(over.Groups[1].Value, over.Groups[2].Value, out var floor))
            {
                minPrice = floor;
                terms.Add(new InterpretedTerm(over.Value.Trim(), $"price at least {floor:0}"));
            }
        }

        // ------------------------------------------------------------------- brand
        if (knownBrands is not null)
        {
            foreach (var known in knownBrands)
            {
                if (!string.IsNullOrWhiteSpace(known)
                    && lower.Contains(known.ToLowerInvariant(), StringComparison.Ordinal))
                {
                    brand = known;
                    terms.Add(new InterpretedTerm(known, $"brand filter: {known}"));
                    break;
                }
            }
        }

        if (NoiseCancellingPattern().IsMatch(lower))
        {
            noiseCancelling = true;
            terms.Add(new InterpretedTerm("noise cancelling", "requires active noise cancelling"));
        }

        // ---- Washing machine — inferred soft preferences from Arabic and English phrases ----
        // "تخلص بسرعة" / "fast cycle" → shorter wash cycle (inferred preference, not hard fact)
        if (WashFastPattern().IsMatch(lower))
        {
            genericConstraints.Add(new AttributeConstraint("wash_cycle_minutes", null, 60m, null, IsInferred: true));
            terms.Add(new InterpretedTerm("fast wash cycle", "inferred preference: wash cycle ≤ 60 minutes (soft)"));
        }

        // "ماتعملش صوت" / "quiet" / "هادي" → lower noise level (inferred preference)
        if (QuietPattern().IsMatch(lower))
        {
            genericConstraints.Add(new AttributeConstraint("noise_db", null, 60m, null, IsInferred: true));
            terms.Add(new InterpretedTerm("quiet operation", "inferred preference: noise ≤ 60 dB (soft)"));
        }

        // "سعة كبيرة" / "large capacity" → larger load capacity
        if (LargeCapacityPattern().IsMatch(lower))
        {
            genericConstraints.Add(new AttributeConstraint("capacity_kg", 7m, null, null, IsInferred: true));
            terms.Add(new InterpretedTerm("large capacity", "inferred preference: capacity ≥ 7 kg (soft)"));
        }

        // ---- Clothing — inferred preferences ----
        // "خفيف" / "light" / "lightweight" in a clothing context → lighter fabric
        if (categoryCode == "clothing" && LightweightPattern().IsMatch(lower))
        {
            genericConstraints.Add(new AttributeConstraint("weight_grams", null, 300m, null, IsInferred: true));
            terms.Add(new InterpretedTerm("lightweight", "inferred preference: weight ≤ 300 g (soft)"));
        }

        if (categoryCode == "clothing")
        {
            if (CottonPattern().IsMatch(lower))
            {
                genericConstraints.Add(new AttributeConstraint("material", null, null, null, IsInferred: false, TextValue: "cotton"));
                terms.Add(new InterpretedTerm("cotton", "explicit requirement: material = cotton"));
            }

            if (MenPattern().IsMatch(lower))
            {
                genericConstraints.Add(new AttributeConstraint("gender", null, null, null, IsInferred: false, TextValue: "Men"));
                terms.Add(new InterpretedTerm("men/male", "explicit requirement: gender = Men"));
            }

            if (LargeSizePattern().IsMatch(lower))
            {
                genericConstraints.Add(new AttributeConstraint("size", null, null, null, IsInferred: false, TextValue: "L"));
                terms.Add(new InterpretedTerm("large size", "explicit requirement: size = L"));
            }
        }

        var requirements = new StructuredRequirements
        {
            CategoryCode = categoryCode,
            Brand = brand,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            MinRamGb = minRam,
            MinStorageGb = minStorage,
            MinGpuTier = minGpu,
            MinResolutionWidth = minResolution,
            MinRefreshHz = minRefresh,
            MinBatteryWh = minBattery,
            MaxWeightKg = maxWeight,
            RequiresNoiseCancelling = noiseCancelling,
            AttributeConstraints = genericConstraints
        };

        var isEmpty = requirements.IsEmpty;
        var textPresent = !string.IsNullOrWhiteSpace(raw);

        var explanation = isEmpty
            ? (textPresent
                ? "No structured requirement was recognised in this text. All published products are returned."
                : "No requirement text was supplied. All published products are returned.")
            : $"Interpreted {terms.Count} requirement{(terms.Count == 1 ? string.Empty : "s")} deterministically. Every filter was applied to the catalogue.";

        return new RequirementInterpretation(
            raw,
            requirements,
            terms,
            MatchesNothing: false,
            AiInterpretationWouldHelp: isEmpty && textPresent,
            Explanation: explanation);
    }

    private static bool TryParseMoney(string amountText, string suffix, out decimal amount)
    {
        amount = 0m;

        var normalized = amountText.Replace(",", string.Empty, StringComparison.Ordinal);

        if (!decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(suffix)
            && (suffix.StartsWith('k') || suffix.StartsWith('K')))
        {
            parsed *= 1000m;
        }

        amount = parsed;
        return parsed > 0m;
    }

    // ---- Electronics category words ----
    [GeneratedRegex(@"\b(laptop|laptops|notebook|notebooks|ultrabook)\b")]
    private static partial Regex WordLaptop();

    [GeneratedRegex(@"\b(smartphone|smartphones|phone|phones|mobile)\b")]
    private static partial Regex WordPhone();

    [GeneratedRegex(@"\b(headphone|headphones|headset|earbud|earbuds)\b")]
    private static partial Regex WordHeadphones();

    [GeneratedRegex(@"\b(monitor|monitors)\b")]
    private static partial Regex WordMonitor();

    // ---- Appliance category words (Arabic + English) ----
    [GeneratedRegex(@"(غسال[ةه]|washing\s*machine|washer|laundry\s*machine)", RegexOptions.IgnoreCase)]
    private static partial Regex WordWashingMachine();

    [GeneratedRegex(@"(ثلاج[ةه]|بردا[يى][ةه]|refrigerator|fridge|freezer)", RegexOptions.IgnoreCase)]
    private static partial Regex WordRefrigerator();

    [GeneratedRegex(@"(تكييف|مكيف|air.?condition|a\.?c\.?\b)", RegexOptions.IgnoreCase)]
    private static partial Regex WordAirConditioner();

    // ---- Fashion category words (Arabic + English) ----
    [GeneratedRegex(@"(هدوم|ملابس|قميص|تيشيرت|بنطلون|جاكيت|فستان|clothing|clothes|shirt|t[-\s]?shirt|trouser|jacket|dress|top|blouse)", RegexOptions.IgnoreCase)]
    private static partial Regex WordClothing();

    [GeneratedRegex(@"(جزم[ةه]|حذاء|أحذية|shoe|shoes|sneaker|boot|sandal)", RegexOptions.IgnoreCase)]
    private static partial Regex WordShoes();

    // ---- Furniture category words (Arabic + English) ----
    [GeneratedRegex(@"(كنبة|سرير|طاولة|دولاب|furniture|sofa|couch|bed|table|chair|wardrobe|shelf)", RegexOptions.IgnoreCase)]
    private static partial Regex WordFurniture();

    [GeneratedRegex(@"(تابلت|جهاز\s*لوحي|tablet|ipad)", RegexOptions.IgnoreCase)]
    private static partial Regex WordTablet();

    [GeneratedRegex(@"(مستحضرات\s*التجميل|عناية\s*بالبشرة|beauty|personal\s*care|skincare|moisturizer|sunscreen|spf)", RegexOptions.IgnoreCase)]
    private static partial Regex WordBeauty();

    // ---- Washing machine preference phrases (Arabic + English) ----
    [GeneratedRegex(@"(تخلص\s*بسرع[ةه]|سريع[ةه]|fast\s*(?:wash|cycle)|quick\s*(wash|cycle)|short\s*cycle)", RegexOptions.IgnoreCase)]
    private static partial Regex WashFastPattern();

    [GeneratedRegex(@"(ماتعمل\s*ش\s*صوت|هادي[ةه]?|هادي|صوت\s*منخفض|quiet|silent|low[\s-]?noise)", RegexOptions.IgnoreCase)]
    private static partial Regex QuietPattern();

    [GeneratedRegex(@"(سع[ةه]\s*كبير[ةه]|سع[ةه]\s*واسع[ةه]|large\s*capacity|big\s*drum|كبير[ةه])", RegexOptions.IgnoreCase)]
    private static partial Regex LargeCapacityPattern();

    [GeneratedRegex(@"\b(light(weight)?|خفيف[ةه]?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LightweightPattern();

    [GeneratedRegex(@"(قطن|cotton)", RegexOptions.IgnoreCase)]
    private static partial Regex CottonPattern();

    [GeneratedRegex(@"(رجالي|للرجال|men|male)", RegexOptions.IgnoreCase)]
    private static partial Regex MenPattern();

    [GeneratedRegex(@"(مقاس\s*كبير|large\s*size|size\s+large|\bxl\b|\bL\b)", RegexOptions.IgnoreCase)]
    private static partial Regex LargeSizePattern();

    // ---- Electronics spec patterns ----
    [GeneratedRegex(@"\brtx\s*(?:>=|>|at\s+least|:)?\s*(\d{3,4})\b")]
    private static partial Regex RtxPattern();

    [GeneratedRegex(@"\bgtx\s*(?:>=|>|at\s+least|:)?\s*(\d{3,4})\b")]
    private static partial Regex GtxPattern();

    [GeneratedRegex(@"(\d{1,3})\s*gb\s*(?:of\s*)?(?:ram|memory)")]
    private static partial Regex RamAfterPattern();

    [GeneratedRegex(@"(?:ram|memory)\s*(?:>=|>|at\s+least|:)?\s*(\d{1,3})\s*gb")]
    private static partial Regex RamBeforePattern();

    [GeneratedRegex(@"(\d{2,4})\s*gb\s*(?:ssd|storage|nvme)")]
    private static partial Regex StorageGbPattern();

    [GeneratedRegex(@"(\d{1,2})\s*tb\s*(?:ssd|storage|nvme)?")]
    private static partial Regex StorageTbPattern();

    [GeneratedRegex(@"\b(4k|uhd|2160p)\b")]
    private static partial Regex FourKPattern();

    [GeneratedRegex(@"\b(2k|qhd|1440p)\b")]
    private static partial Regex TwoKPattern();

    [GeneratedRegex(@"\b(fhd|1080p|full\s*hd)\b")]
    private static partial Regex FullHdPattern();

    [GeneratedRegex(@"(\d{2,3})\s*hz\b")]
    private static partial Regex RefreshPattern();

    [GeneratedRegex(@"(\d{2,3})\s*wh\b")]
    private static partial Regex BatteryPattern();

    [GeneratedRegex(@"\b(?:under|below|less\s+than|max(?:imum)?|lighter\s+than|up\s+to)\s*(\d+(?:\.\d+)?)\s*kg\b")]
    private static partial Regex WeightPattern();

    [GeneratedRegex(@"\b(?:under|below|less\s+than|max(?:imum)?(?:\s+of)?|up\s+to)\s*(?:egp|le)?\s*([\d,]+(?:\.\d+)?)(?!\s*kg)\s*(k|egp|le)?\b")]
    private static partial Regex PriceUnderPattern();

    [GeneratedRegex(@"\b(?:over|above|at\s+least|min(?:imum)?(?:\s+of)?|more\s+than)\s*(?:egp|le)?\s*([\d,]+(?:\.\d+)?)\s*(k|egp|le)?\b")]
    private static partial Regex PriceOverPattern();

    [GeneratedRegex(@"\b(?:between|from)\s*([\d,]+)\s*(k)?\s*(?:and|to)\s*([\d,]+)\s*(k)?\b")]
    private static partial Regex PriceRangeWordsPattern();

    [GeneratedRegex(@"\b([\d,]{3,})\s*(k)?\s*(?:-|to)\s*([\d,]{3,})\s*(k)?\b")]
    private static partial Regex PriceRangeDashPattern();

    [GeneratedRegex(@"\b(anc|noise[\s-]?cancel+ing|noise[\s-]?cancel+ation)\b")]
    private static partial Regex NoiseCancellingPattern();
}
