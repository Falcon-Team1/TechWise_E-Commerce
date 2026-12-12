using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TechWise.Application.Catalog;
using TechWise.Application.Search;
using TechWise.Domain.Entities;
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
    AiCatalogueSearchService aiSearch,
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

        // Traditional name / model / SKU lookup is answered by the catalogue itself. It runs before
        // any AI attempt, so an exact product lookup can never incur a provider call or drift to a
        // broader text match.
        var exactLookup = await TryExactLookupAsync(text, request, cancellationToken).ConfigureAwait(false);

        if (exactLookup is not null)
        {
            return exactLookup;
        }

        // The AI-assisted path is primary when a provider is configured. Its attempt carries an
        // explicit reason when it did not run, so the UI can label the deterministic fallback
        // honestly instead of implying a model interpreted the sentence.
        var aiAttempt = await aiSearch.TrySearchAsync(request, cancellationToken).ConfigureAwait(false);

        if (aiAttempt.Response is not null)
        {
            return DiscoveryRanker.Enrich(aiAttempt.Response, text);
        }

        // When the AI-assisted path does not apply, the deterministic parser (the original search
        // engine) interprets the request. It has no provider dependency, so search still works
        // offline and every filter it emits is executed by the same SQL catalogue query.
        logger.LogDebug(
            "AI-assisted search was not applied ({Reason}); using the deterministic parser.",
            aiAttempt.FallbackReason ?? "unspecified");

        var brands = await context.Products
            .AsNoTracking()
            .Select(product => product.BrandReference)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var interpretation = Interpret(text, brands);

        var results = await catalog.QueryAsync(
            new ProductQuery(interpretation.Requirements, request.Sort, request.Page, request.PageSize),
            cancellationToken).ConfigureAwait(false);

        return DiscoveryRanker.Enrich(
            new SearchResponse(
                interpretation,
                results,
                AiSearchExecutors.Deterministic,
                aiAttempt.FallbackReason),
            text);
    }

    /// <summary>
    /// Answers a traditional name, model-number, or SKU lookup directly from the catalogue. Returns
    /// <c>null</c> when the text is not an unambiguous exact lookup, so ordinary prose still reaches
    /// the needs-based interpreter. No AI provider is consulted on any path.
    /// </summary>
    private async Task<SearchResponse?> TryExactLookupAsync(
        string text,
        SearchRequest request,
        CancellationToken cancellationToken)
    {
        var lookup = text.Trim();

        if (lookup.Length < 2 || lookup.Length > 120)
        {
            return null;
        }

        // A full sentence is a needs request, not a product lookup. Requiring a small token count
        // keeps prose such as "a quiet laptop for university" out of the exact path.
        if (lookup.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 6)
        {
            return null;
        }

        var identifierCodes = new[]
        {
            "isbn", "sku", "sku_code", "ean", "upc", "gtin", "mpn", "model_number"
        };

        var matches = await context.Products
            .AsNoTracking()
            .Where(product => product.StatusCode == ProductStatusCodeCodes.Published)
            .Where(product =>
                product.Name == lookup
                || product.ModelNumber == lookup
                || product.Facts.Any(fact =>
                    !fact.IsSuperseded
                    && fact.NormalizedValue == lookup
                    && fact.AttributeDefinition != null
                    && identifierCodes.Contains(fact.AttributeDefinition.AttributeCode)))
            .Select(product => new
            {
                product.ProductId,
                product.Name,
                product.BrandReference,
                product.ModelNumber
            })
            .Take(2)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (matches.Count != 1)
        {
            return null;
        }

        var match = matches[0];
        var requirements = new StructuredRequirements
        {
            ExactProductId = match.ProductId,
            QueryText = lookup
        };

        var results = await catalog.QueryAsync(
            new ProductQuery(requirements, request.Sort, request.Page, request.PageSize),
            cancellationToken).ConfigureAwait(false);

        if (results.Total == 0)
        {
            return null;
        }

        var terms = new List<InterpretedTerm>
        {
            new(match.Name, "exact catalogue product name"),
            new(match.ModelNumber, "manufacturer model number")
        };

        if (!string.Equals(lookup, match.Name, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(lookup, match.ModelNumber, StringComparison.OrdinalIgnoreCase))
        {
            terms.Add(new InterpretedTerm(lookup, "recorded product identifier"));
        }

        var interpretation = new RequirementInterpretation(
            text,
            requirements,
            terms,
            MatchesNothing: false,
            AiInterpretationWouldHelp: false,
            Explanation:
                $"Answered by an exact catalogue match for {match.BrandReference} {match.Name}. "
                + "No AI provider was called and no other product was substituted.");

        return new SearchResponse(
            interpretation,
            results,
            AiSearchExecutors.ExactMatch);
    }

    /// <summary>
    /// Re-executes the shopper's edited interpretation. This deliberately bypasses the prose
    /// interpreter: the edited filters are already structured, and they run through the exact same
    /// typed <see cref="ProductQuery"/> execution as every other search.
    /// </summary>
    public async Task<SearchResponse> RefineAsync(
        RefineSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Requirements);

        var terms = Describe(request.Requirements);
        var explanation = request.AiInterpreted
            ? "Filters were refined from the AI interpretation. Every remaining filter was validated and executed by the same typed catalogue query."
            : "Filters were refined. Every remaining filter was executed by the same typed catalogue query.";

        var interpretation = new RequirementInterpretation(
            request.AiInterpreted ? "AI interpretation, refined by the shopper" : "Refined search",
            request.Requirements,
            terms,
            MatchesNothing: false,
            AiInterpretationWouldHelp: false,
            Explanation: explanation);

        var results = await catalog.QueryAsync(
            new ProductQuery(request.Requirements, request.Sort, request.Page, request.PageSize),
            cancellationToken).ConfigureAwait(false);

        return DiscoveryRanker.Enrich(
            new SearchResponse(
                interpretation,
                results,
                request.AiInterpreted
                    ? "ai-assisted+refined"
                    : "deterministic-backend+refined"),
            request.Requirements.QueryText ?? string.Empty);
    }

    private static IReadOnlyList<InterpretedTerm> Describe(StructuredRequirements requirements)
    {
        var terms = new List<InterpretedTerm>();

        if (!string.IsNullOrWhiteSpace(requirements.CategoryCode))
        {
            terms.Add(new InterpretedTerm(requirements.CategoryCode, "category filter"));
        }

        if (!string.IsNullOrWhiteSpace(requirements.Brand))
        {
            terms.Add(new InterpretedTerm(requirements.Brand, "brand filter"));
        }

        if (requirements.MinPrice is { } minPrice && requirements.MaxPrice is { } maxPrice)
        {
            terms.Add(new InterpretedTerm($"price {minPrice:0.##}-{maxPrice:0.##}", "price range"));
        }
        else if (requirements.MinPrice is { } floor)
        {
            terms.Add(new InterpretedTerm($"over {floor:0.##}", "minimum price"));
        }
        else if (requirements.MaxPrice is { } ceiling)
        {
            terms.Add(new InterpretedTerm($"under {ceiling:0.##}", "maximum price"));
        }

        foreach (var constraint in requirements.AttributeConstraints)
        {
            var value = constraint.TextValue
                ?? (constraint.BooleanValue is { } flag ? (flag ? "true" : "false") : null)
                ?? (constraint.MinValue is { } low && constraint.MaxValue is { } high ? $"{low:0.##}-{high:0.##}" : null)
                ?? (constraint.MinValue is { } minimum ? $"at least {minimum:0.##}" : null)
                ?? (constraint.MaxValue is { } maximum ? $"at most {maximum:0.##}" : null)
                ?? "recorded";

            terms.Add(new InterpretedTerm(
                $"{constraint.AttributeCode}: {value}",
                constraint.IsInferred ? "inferred preference" : "required filter"));
        }

        return terms;
    }

    /// <summary>Pure parser, exposed for unit tests.</summary>
    public static RequirementInterpretation Interpret(string? text, IReadOnlyCollection<string>? knownBrands = null)
    {
        var raw = (text ?? string.Empty).Trim();
        var lower = raw.ToLowerInvariant();
        var terms = new List<InterpretedTerm>();
        // An explicit Egyptian-pound budget is recorded as intent but never compared raw against
        // GBP/USD offers: there is no approved conversion in this demo.
        var currencyMention = CurrencyMentionPattern().IsMatch(lower);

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

        if (currencyMention)
        {
            var budget = BudgetPattern().Match(lower);

            if (budget.Success)
            {
                terms.Add(new InterpretedTerm(budget.Value.Trim(), $"budget {budget.Groups[1].Value} EGP (no conversion applied)"));
            }

            // The catalogue records GBP/USD offers. Keeping the numeric budget would compare
            // 2,000 EGP with 2,000 GBP, so the budget is surfaced as a limitation instead.
            minPrice = null;
            maxPrice = null;
            terms.RemoveAll(term => term.Meaning.Contains("price", StringComparison.OrdinalIgnoreCase));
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
            if (categoryCode == "headphones")
            {
                // Noise isolation is a subjective preference unless the shopper says it is a hard
                // requirement. Treating it as hard would empty the category whenever ANC facts are
                // unrecorded, which is not the same as proving the headphones are not isolating.
                terms.Add(new InterpretedTerm("noise cancelling", "preference: active noise cancelling (soft; recorded evidence may be missing)"));
            }
            else
            {
                noiseCancelling = true;
                terms.Add(new InterpretedTerm("noise cancelling", "requires active noise cancelling"));
            }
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
    [GeneratedRegex(@"\b(laptop|laptops|notebook|notebooks|ultrabook)\b|لاب\s*توب|لابتوب|لاب", RegexOptions.IgnoreCase)]
    private static partial Regex WordLaptop();

    [GeneratedRegex(@"\b(smartphone|smartphones|phone|phones|mobile)\b")]
    private static partial Regex WordPhone();

    [GeneratedRegex(@"\b(headphone|headphones|headset|earbud|earbuds)\b|سماع|هيدفون|إيربودز|ايربودز", RegexOptions.IgnoreCase)]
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

    [GeneratedRegex(@"\b(anc|noise[\s-]?cancel+ing|noise[\s-]?cancel+ation)\b|عازل|عزل|إلغاء\s*الضوضاء|الضوضاء", RegexOptions.IgnoreCase)]
    private static partial Regex NoiseCancellingPattern();

    [GeneratedRegex(@"\b(egp|le)\b|جنيه|ج\.م", RegexOptions.IgnoreCase)]
    private static partial Regex CurrencyMentionPattern();

    [GeneratedRegex(@"(?:بميزانية|ميزانية|budget)\s*([\d,]+)", RegexOptions.IgnoreCase)]
    private static partial Regex BudgetPattern();
}
