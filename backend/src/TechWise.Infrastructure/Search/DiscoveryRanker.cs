using System.Globalization;
using System.Text.RegularExpressions;
using TechWise.Application.Catalog;
using TechWise.Application.Search;

namespace TechWise.Infrastructure.Search;

/// <summary>
/// Turns the eligible candidates returned by the typed catalogue query into the owner's
/// one-submission discovery view: a balanced-overall group first, then distinct specialist
/// alternatives that are demonstrably stronger in one requested aspect.
/// <para>
/// The ranker only compares recorded facts. A missing fact is treated as neutral for ordering, not
/// as a poor value, and a trade-off sentence is emitted only when both sides of the comparison have
/// evidence. It never invents a specification, rating, or marketing claim.
/// </para>
/// </summary>
public static class DiscoveryRanker
{
    public static SearchResponse Enrich(SearchResponse response, string requestText)
    {
        if (response.Discovery is not null)
        {
            return response;
        }

        var items = response.Results.Items;

        if (items.Count == 0)
        {
            var emptyNote = response.Results.Total == 0
                ? "No eligible product satisfies every hard requirement. The closest matches would require relaxing one of them."
                : null;

            return response with { Discovery = new DiscoveryResult([], [], emptyNote) };
        }

        var category = items[0].Product.CategoryCode;
        var needs = DetectNeeds(requestText);
        var note = CurrencyNote(response.Interpretation.Requirements, items, requestText);
        var weightNote = category == "laptops"
            && needs.Carry
            && items.All(item => Num(item, "weight_kg") is null)
                ? "No weight is recorded for these laptops, so portability could not be scored; the ranking uses the recorded graphics, memory, storage and price facts."
                : null;
        var ancNote = category == "headphones"
            && needs.NoiseCancelling
            && items.All(item => Bool(item, "noise_cancelling") is null)
                ? "No noise-cancelling fact is recorded for these headphones, so it stayed a preference and was not used to exclude products."
                : null;

        var discovery = category switch
        {
            "laptops" => BuildLaptops(items, needs),
            "headphones" => BuildHeadphones(items, needs),
            _ => BuildGeneric(items, needs)
        };

        var notes = new[] { discovery.Note, note, weightNote, ancNote }.Where(value => !string.IsNullOrWhiteSpace(value)).ToList();

        if (notes.Count > 0)
        {
            discovery = discovery with { Note = string.Join(" ", notes) };
        }

        return response with { Discovery = discovery };
    }

    private sealed record NeedFlags(
        bool Carry,
        bool Gaming,
        bool Battery,
        bool NoiseCancelling,
        bool Value,
        bool Study);

    private sealed record Row(
        RankedProduct Source,
        decimal? WeightKg,
        decimal? GpuTier,
        decimal? RamGb,
        decimal? StorageGb,
        decimal? BatteryWh,
        decimal? BatteryHours,
        bool? NoiseCancelling,
        decimal? Price)
    {
        public Guid Id => Source.Product.ProductId;
    }

    private static NeedFlags DetectNeeds(string text)
    {
        var haystack = text ?? string.Empty;

        return new NeedFlags(
            Carry: Has(haystack, "carry", "carrying", "portable", "portability", "light", "lighter", "weight", "daily", "commut", "محمول", "خفيف", "كل يوم", "الجامعة", "المحاضرات", "شنطة", "بتنقل", "التنقل"),
            Gaming: Has(haystack, "gaming", "game", "games", "gamer", "ألعاب", "لعب", "جيمنج", "الألعاب"),
            Battery: Has(haystack, "battery", "runtime", "بطار", "شحن"),
            NoiseCancelling: Has(haystack, "noise", "anc", "cancel", "cancelling", "عزل", "ضوضاء", "الضوضاء"),
            Value: Has(haystack, "budget", "cheap", "cheaper", "value", "affordable", "price", "رخيص", "سعر", "ميزانية", "أرخص", "اقتصادي"),
            Study: Has(haystack, "university", "student", "study", "lecture", "school", "جامعة", "طالب", "محاضرات", "مذاكرة"));
    }

    private static bool Has(string text, params string[] terms) =>
        terms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static DiscoveryResult BuildLaptops(IReadOnlyList<RankedProduct> items, NeedFlags needs)
    {
        var rows = items.Select(RowFor).ToList();
        var weights = rows.Where(row => row.WeightKg is not null).Select(row => row.WeightKg!.Value).ToList();
        var gpus = rows.Where(row => row.GpuTier is not null).Select(row => row.GpuTier!.Value).ToList();
        var prices = rows.Where(row => row.Price is not null).Select(row => row.Price!.Value).ToList();

        double Portability(Row row) => NormaliseInverse(row.WeightKg, weights);
        double Graphics(Row row) => Normalise(row.GpuTier, gpus);
        double Value(Row row) => NormaliseInverse(row.Price, prices);

        double Balanced(Row row) => needs switch
        {
            { Carry: true, Gaming: true } => 0.45 * Portability(row) + 0.45 * Graphics(row) + 0.10 * Value(row),
            { Carry: true } => 0.70 * Portability(row) + 0.20 * Graphics(row) + 0.10 * Value(row),
            { Gaming: true } => 0.20 * Portability(row) + 0.70 * Graphics(row) + 0.10 * Value(row),
            _ => 0.40 * Portability(row) + 0.40 * Graphics(row) + 0.20 * Value(row)
        };

        // Portability is only comparable when at least two weights were recorded. With no weight
        // facts every laptop scores the same neutral value, so the labels must not claim a carrying
        // advantage the catalogue cannot support.
        var carryEvidence = weights.Count >= 2;

        var ordered = rows
            .OrderByDescending(Balanced)
            .ThenBy(row => row.Price ?? decimal.MaxValue)
            .ToList();

        var balancedRows = ordered.Take(3).ToList();
        var balancedCards = balancedRows
            .Select((row, index) => Card(
                row,
                "balanced",
                index == 0 ? BalancedBestFor(needs, carryEvidence) : "Balanced overall match",
                null,
                Balanced(row),
                LaptopReasons(row)))
            .ToList();

        var leader = balancedRows[0];
        var specialistRows = new List<(Row Row, string BestFor, string? TradeOff, double Score, IReadOnlyList<DiscoveryReason> Reasons)>();

        var lightest = rows
            .Where(row => row.WeightKg is not null)
            .OrderBy(row => row.WeightKg)
            .ThenBy(row => row.Price ?? decimal.MaxValue)
            .FirstOrDefault();

        if (lightest is not null
            && lightest.Id != leader.Id
            && (leader.WeightKg is null || lightest.WeightKg < leader.WeightKg))
        {
            var tradeOff = leader.WeightKg is not null && leader.GpuTier is not null && lightest.GpuTier is not null
                ? $"Lighter by {(leader.WeightKg.Value - lightest.WeightKg!.Value):0.00} kg than the leading balanced option, but its recorded graphics tier is {lightest.GpuTier} versus {leader.GpuTier}."
                : $"Lighter than the leading balanced option at {lightest.WeightKg:0.00} kg.";

            specialistRows.Add((lightest, "Daily carrying: lighter than the balanced pick", tradeOff, Portability(lightest) * 0.8 + Graphics(lightest) * 0.2, LaptopReasons(lightest)));
        }

        var strongestGaming = rows
            .Where(row => row.GpuTier is not null)
            .OrderByDescending(row => row.GpuTier)
            .ThenBy(row => row.Price ?? decimal.MaxValue)
            .FirstOrDefault();

        if (strongestGaming is not null
            && strongestGaming.Id != leader.Id
            && strongestGaming.Id != lightest?.Id
            && (leader.GpuTier is null || strongestGaming.GpuTier > leader.GpuTier))
        {
            var tradeOff = leader.WeightKg is not null && strongestGaming.WeightKg is not null && leader.GpuTier is not null
                ? $"Higher recorded graphics tier ({strongestGaming.GpuTier} versus {leader.GpuTier}), but heavier by {(strongestGaming.WeightKg.Value - leader.WeightKg.Value):0.00} kg."
                : $"Higher recorded graphics tier ({strongestGaming.GpuTier}) than the leading balanced option.";

            specialistRows.Add((strongestGaming, "Gaming performance: stronger recorded graphics", tradeOff, Graphics(strongestGaming) * 0.8 + Portability(strongestGaming) * 0.2, LaptopReasons(strongestGaming)));
        }

        var groups = new List<DiscoveryGroup>
        {
            new(
                "balanced",
                "Best overall matches",
                "Ranked across the needs in your request using recorded facts, not brand names or marketing labels.",
                balancedCards)
        };

        if (specialistRows.Count > 0)
        {
            groups.Add(new DiscoveryGroup(
                "specialist",
                "Specialist alternatives",
                "Each alternative is demonstrably stronger in one requested aspect; its trade-off is stated against the leading balanced option.",
                specialistRows
                    .Select(entry => Card(entry.Row, "specialist", entry.BestFor, entry.TradeOff, entry.Score, entry.Reasons))
                    .ToList()));
        }

        return new DiscoveryResult(groups, RequestedNeeds(needs), null);
    }

    private static DiscoveryResult BuildHeadphones(IReadOnlyList<RankedProduct> items, NeedFlags needs)
    {
        var rows = items.Select(RowFor).ToList();
        var batteries = rows.Where(row => row.BatteryHours is not null).Select(row => row.BatteryHours!.Value).ToList();
        var prices = rows.Where(row => row.Price is not null).Select(row => row.Price!.Value).ToList();

        double Anc(Row row) => row.NoiseCancelling switch
        {
            true => 1.0,
            false => 0.0,
            null => 0.5
        };

        double Battery(Row row) => Normalise(row.BatteryHours, batteries);
        double Value(Row row) => NormaliseInverse(row.Price, prices);

        double Balanced(Row row) => needs.NoiseCancelling
            ? 0.55 * Anc(row) + 0.30 * Battery(row) + 0.15 * Value(row)
            : 0.30 * Anc(row) + 0.50 * Battery(row) + 0.20 * Value(row);

        var ordered = rows
            .OrderByDescending(Balanced)
            .ThenBy(row => row.Price ?? decimal.MaxValue)
            .ToList();

        var balancedRows = ordered.Take(3).ToList();
        var leader = balancedRows[0];
        var balancedCards = balancedRows
            .Select((row, index) => Card(
                row,
                "balanced",
                index == 0 ? HeadphoneBestFor(needs) : "Balanced overall match",
                null,
                Balanced(row),
                HeadphoneReasons(row)))
            .ToList();

        var specialistRows = new List<(Row Row, string BestFor, string? TradeOff, double Score, IReadOnlyList<DiscoveryReason> Reasons)>();

        var bestAnc = rows
            .Where(row => row.NoiseCancelling == true)
            .OrderByDescending(Battery)
            .ThenBy(row => row.Price ?? decimal.MaxValue)
            .FirstOrDefault();

        if (bestAnc is not null && bestAnc.Id != leader.Id)
        {
            var tradeOff = leader.NoiseCancelling == false || leader.NoiseCancelling is null
                ? $"Recorded active noise cancelling, which the leading balanced option does not prove; battery is {bestAnc.BatteryHours?.ToString("0.#") ?? "unrecorded"} hours."
                : null;

            specialistRows.Add((bestAnc, "Noise cancelling for noisy commutes", tradeOff, Anc(bestAnc) * 0.7 + Battery(bestAnc) * 0.3, HeadphoneReasons(bestAnc)));
        }

        var longestBattery = rows
            .Where(row => row.BatteryHours is not null)
            .OrderByDescending(row => row.BatteryHours)
            .ThenBy(row => row.Price ?? decimal.MaxValue)
            .FirstOrDefault();

        if (longestBattery is not null
            && longestBattery.Id != leader.Id
            && longestBattery.Id != bestAnc?.Id
            && (leader.BatteryHours is null || longestBattery.BatteryHours > leader.BatteryHours))
        {
            var tradeOff = leader.BatteryHours is not null
                ? $"Longer recorded battery life ({longestBattery.BatteryHours:0.#} h versus {leader.BatteryHours:0.#} h), with noise cancelling {(longestBattery.NoiseCancelling == true ? "recorded" : "not proven")}."
                : $"Longer recorded battery life at {longestBattery.BatteryHours:0.#} hours.";

            specialistRows.Add((longestBattery, "Long battery life for all-day use", tradeOff, Battery(longestBattery) * 0.8 + Anc(longestBattery) * 0.2, HeadphoneReasons(longestBattery)));
        }

        var groups = new List<DiscoveryGroup>
        {
            new(
                "balanced",
                "Best overall matches",
                "Ranked across the needs in your request using recorded battery, noise-cancelling and price facts.",
                balancedCards)
        };

        if (specialistRows.Count > 0)
        {
            groups.Add(new DiscoveryGroup(
                "specialist",
                "Specialist alternatives",
                "Each alternative is demonstrably stronger in one requested aspect; its trade-off is stated against the leading balanced option.",
                specialistRows
                    .Select(entry => Card(entry.Row, "specialist", entry.BestFor, entry.TradeOff, entry.Score, entry.Reasons))
                    .ToList()));
        }

        return new DiscoveryResult(groups, RequestedNeeds(needs), null);
    }

    private static DiscoveryResult BuildGeneric(IReadOnlyList<RankedProduct> items, NeedFlags needs)
    {
        var cards = items
            .Take(3)
            .Select(item => Card(
                RowFor(item),
                "balanced",
                needs.Value ? "Best value match for your request" : "Closest overall match for your request",
                null,
                item.MatchScore,
                GenericReasons(item)))
            .ToList();

        return new DiscoveryResult(
            [new DiscoveryGroup("balanced", "Best overall matches", "Ordered by the recorded facts that match your request.", cards)],
            RequestedNeeds(needs),
            null);
    }

    private static Row RowFor(RankedProduct item) => new(
        item,
        Num(item, "weight_kg"),
        Num(item, "gpu_tier"),
        Num(item, "ram_gb"),
        Num(item, "storage_gb"),
        Num(item, "battery_wh"),
        Num(item, "battery_hours"),
        Bool(item, "noise_cancelling"),
        item.Product.ReferencePrice);

    private static DiscoveryCard Card(
        Row row,
        string group,
        string bestFor,
        string? tradeOff,
        double score,
        IReadOnlyList<DiscoveryReason> reasons) => new(
            row.Source.Product.ProductId,
            row.Source.Product.Name,
            row.Source.Product.Brand,
            row.Source.Product.CategoryCode,
            row.Source.Product.ReferencePrice,
            row.Source.Product.CurrencyCode,
            group,
            bestFor,
            tradeOff,
            Math.Round(score, 3),
            reasons,
            row.Source.Product.Images);

    private static IReadOnlyList<DiscoveryReason> LaptopReasons(Row row)
    {
        var reasons = new List<DiscoveryReason>();

        if (row.WeightKg is not null)
        {
            reasons.Add(new DiscoveryReason("Weight", $"{row.WeightKg:0.00} kg recorded", "weight_kg"));
        }

        if (row.GpuTier is not null)
        {
            reasons.Add(new DiscoveryReason("Recorded graphics tier", $"{row.GpuTier:0}", "gpu_tier"));
        }

        if (row.RamGb is not null)
        {
            reasons.Add(new DiscoveryReason("Memory", $"{row.RamGb:0.#} GB recorded", "ram_gb"));
        }

        if (row.StorageGb is not null)
        {
            reasons.Add(new DiscoveryReason("Storage", $"{row.StorageGb:0.#} GB recorded", "storage_gb"));
        }

        if (row.BatteryWh is not null)
        {
            reasons.Add(new DiscoveryReason("Battery capacity", $"{row.BatteryWh:0.#} Wh recorded", "battery_wh"));
        }

        if (row.Price is not null)
        {
            reasons.Add(new DiscoveryReason("Observed price", $"{row.Price:0.00} {row.Source.Product.CurrencyCode}", null));
        }

        return reasons;
    }

    private static IReadOnlyList<DiscoveryReason> HeadphoneReasons(Row row)
    {
        var reasons = new List<DiscoveryReason>();

        if (row.BatteryHours is not null)
        {
            reasons.Add(new DiscoveryReason("Battery life", $"{row.BatteryHours:0.#} h recorded", "battery_hours"));
        }

        if (row.NoiseCancelling is not null)
        {
            reasons.Add(new DiscoveryReason("Noise cancelling", row.NoiseCancelling == true ? "Recorded as supported" : "Recorded as not supported", "noise_cancelling"));
        }

        if (row.Price is not null)
        {
            reasons.Add(new DiscoveryReason("Observed price", $"{row.Price:0.00} {row.Source.Product.CurrencyCode}", null));
        }

        return reasons;
    }

    private static IReadOnlyList<DiscoveryReason> GenericReasons(RankedProduct item)
    {
        var reasons = item.MatchReasons
            .Take(3)
            .Select(reason => new DiscoveryReason("Match", reason))
            .ToList();

        if (item.Product.ReferencePrice is not null)
        {
            reasons.Add(new DiscoveryReason("Observed price", $"{item.Product.ReferencePrice:0.00} {item.Product.CurrencyCode}", null));
        }

        return reasons;
    }

    private static string BalancedBestFor(NeedFlags needs, bool carryEvidence) => needs switch
    {
        { Carry: true, Gaming: true } => carryEvidence
            ? "University and gaming together"
            : "Study and gaming; weight not recorded",
        { Carry: true } => carryEvidence ? "Daily carrying" : "Closest match; weight not recorded",
        { Gaming: true } => "Gaming priority",
        { Battery: true } => "Battery life",
        _ => "Best overall match"
    };

    private static string HeadphoneBestFor(NeedFlags needs) => needs switch
    {
        { NoiseCancelling: true, Battery: true } => "Noise cancelling and battery life",
        { NoiseCancelling: true } => "Noise cancelling for commuting",
        { Battery: true } => "All-day battery life",
        _ => "Best overall match"
    };

    private static IReadOnlyList<string> RequestedNeeds(NeedFlags needs)
    {
        var list = new List<string>();

        if (needs.Carry) list.Add("Portability");
        if (needs.Gaming) list.Add("Gaming");
        if (needs.Battery) list.Add("Battery life");
        if (needs.NoiseCancelling) list.Add("Noise cancelling");
        if (needs.Value) list.Add("Value");
        if (needs.Study) list.Add("Study / lectures");

        return list;
    }

    private static string? CurrencyNote(
        StructuredRequirements requirements,
        IReadOnlyList<RankedProduct> items,
        string requestText)
    {
        var mentionsEgp = requestText.Contains("جنيه", StringComparison.Ordinal)
            || requestText.Contains("ج.م", StringComparison.Ordinal)
            || Regex.IsMatch(requestText, @"\b(egp|le)\b", RegexOptions.IgnoreCase);

        if (string.IsNullOrWhiteSpace(requirements.CurrencyCode) && !mentionsEgp)
        {
            return null;
        }

        var requested = string.IsNullOrWhiteSpace(requirements.CurrencyCode)
            ? "EGP"
            : requirements.CurrencyCode.Trim().ToUpperInvariant();
        var observed = items
            .Select(item => item.Product.CurrencyCode)
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (observed.Count == 0 || observed.All(code => string.Equals(code, requested, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        return $"You asked for {requested}. These offers were observed in {string.Join(", ", observed)}. No approved conversion is available, so raw prices are not compared.";
    }

    private static decimal? Num(RankedProduct item, string attributeCode)
    {
        var spec = item.EvidenceSpecs.FirstOrDefault(candidate => string.Equals(candidate.AttributeCode, attributeCode, StringComparison.OrdinalIgnoreCase))
            ?? item.Product.KeySpecs.FirstOrDefault(candidate => string.Equals(candidate.AttributeCode, attributeCode, StringComparison.OrdinalIgnoreCase));

        return ParseNumber(spec?.Value);
    }

    private static bool? Bool(RankedProduct item, string attributeCode)
    {
        var spec = item.EvidenceSpecs.FirstOrDefault(candidate => string.Equals(candidate.AttributeCode, attributeCode, StringComparison.OrdinalIgnoreCase))
            ?? item.Product.KeySpecs.FirstOrDefault(candidate => string.Equals(candidate.AttributeCode, attributeCode, StringComparison.OrdinalIgnoreCase));

        if (spec?.Value is null)
        {
            return null;
        }

        var value = spec.Value.Trim();

        if (bool.TryParse(value, out var parsed))
        {
            return parsed;
        }

        return value.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || value.Equals("supported", StringComparison.OrdinalIgnoreCase)
            || value.Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    private static decimal? ParseNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var match = Regex.Match(value, @"-?\d+(?:[.,]\d+)?");
        if (!match.Success)
        {
            return null;
        }

        return decimal.TryParse(
            match.Value.Replace(',', '.'),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var parsed)
            ? parsed
            : null;
    }

    private static double Normalise(decimal? value, IReadOnlyList<decimal> observed)
    {
        if (value is null || observed.Count < 2)
        {
            return 0.5;
        }

        var min = observed.Min();
        var max = observed.Max();

        return max == min ? 1.0 : (double)((value.Value - min) / (max - min));
    }

    private static double NormaliseInverse(decimal? value, IReadOnlyList<decimal> observed)
    {
        if (value is null || observed.Count < 2)
        {
            return 0.5;
        }

        var min = observed.Min();
        var max = observed.Max();

        return max == min ? 1.0 : (double)((max - value.Value) / (max - min));
    }
}
