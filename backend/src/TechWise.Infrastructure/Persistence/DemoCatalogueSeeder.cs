using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Entities;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Small demonstration catalogue used to exercise deterministic search, compatibility, and the
/// decision engine end to end.
/// <para>
/// <b>This is demo data, not product truth.</b> Every fact is attributed to a single
/// <c>DemoDataset</c> source with <c>Unknown</c> producer type, <c>Unverified</c> verification
/// status, and <c>Unknown</c> confidence, and the API exposes that provenance so the UI can label
/// it. No manufacturer claim is fabricated. Real product truth must arrive through the Product
/// Truth ingestion path (RL-11…RL-13) with real sources.
/// </para>
/// </summary>
public static partial class DemoCatalogueSeeder
{
    private const string DemoSourceReference = "techwise-demo-catalogue/v1";

    private sealed record DemoProduct(
        string CategoryCode,
        string Name,
        string Brand,
        string Model,
        decimal Price,
        string Description,
        Dictionary<string, decimal> NumericFacts,
        Dictionary<string, string> TextFacts);

    private static readonly DemoProduct[] Products =
    [
        new(
            "laptops", "Falcon Strike 15", "Falcon", "FS15-4060", 42000m,
            "15-inch gaming laptop with a dedicated RTX-class GPU.",
            new() { ["ram_gb"] = 16, ["storage_gb"] = 512, ["gpu_tier"] = 4060, ["screen_inches"] = 15.6m, ["resolution_width"] = 2560, ["refresh_hz"] = 165, ["battery_wh"] = 60, ["weight_kg"] = 2.3m },
            new() { ["gpu"] = "NVIDIA GeForce RTX 4060", ["processor"] = "Intel Core i7-13650HX" }),

        new(
            "laptops", "Falcon Air 14", "Falcon", "FA14-1334", 28000m,
            "Light 14-inch ultrabook with a high-resolution display.",
            new() { ["ram_gb"] = 16, ["storage_gb"] = 512, ["gpu_tier"] = 0, ["screen_inches"] = 14, ["resolution_width"] = 2880, ["refresh_hz"] = 90, ["battery_wh"] = 55, ["weight_kg"] = 1.2m },
            new() { ["gpu"] = "Intel Iris Xe Graphics", ["processor"] = "Intel Core i5-1340P" }),

        new(
            "laptops", "Nexus Pro 16", "Nexus", "NP16-4070", 65000m,
            "16-inch creator laptop with 32 GB memory and a colour-accurate panel.",
            new() { ["ram_gb"] = 32, ["storage_gb"] = 1024, ["gpu_tier"] = 4070, ["screen_inches"] = 16, ["resolution_width"] = 2560, ["refresh_hz"] = 240, ["battery_wh"] = 99, ["weight_kg"] = 2.5m },
            new() { ["gpu"] = "NVIDIA GeForce RTX 4070", ["processor"] = "Intel Core i9-13980HX" }),

        new(
            "laptops", "Nexus Essential 15", "Nexus", "NE15-1650", 19000m,
            "Entry-level 15-inch laptop for everyday work.",
            new() { ["ram_gb"] = 8, ["storage_gb"] = 256, ["gpu_tier"] = 1650, ["screen_inches"] = 15.6m, ["resolution_width"] = 1920, ["refresh_hz"] = 60, ["battery_wh"] = 41, ["weight_kg"] = 1.8m },
            new() { ["gpu"] = "NVIDIA GeForce GTX 1650", ["processor"] = "Intel Core i5-1135G7" }),

        new(
            "laptops", "Vertex Gaming 17", "Vertex", "VG17-3050", 33000m,
            "17-inch gaming laptop with a 144 Hz display.",
            new() { ["ram_gb"] = 16, ["storage_gb"] = 512, ["gpu_tier"] = 3050, ["screen_inches"] = 17.3m, ["resolution_width"] = 1920, ["refresh_hz"] = 144, ["battery_wh"] = 63, ["weight_kg"] = 2.6m },
            new() { ["gpu"] = "NVIDIA GeForce RTX 3050", ["processor"] = "AMD Ryzen 7 6800H" }),

        new(
            "smartphones", "Falcon X9", "Falcon", "FX9-256", 31000m,
            "Flagship smartphone with a large OLED display.",
            new() { ["ram_gb"] = 12, ["storage_gb"] = 256, ["screen_inches"] = 6.7m, ["battery_mah"] = 5000, ["main_camera_mp"] = 108 },
            new() { }),

        new(
            "smartphones", "Nexus Nova 5", "Nexus", "NN5-128", 15500m,
            "Compact mid-range smartphone.",
            new() { ["ram_gb"] = 8, ["storage_gb"] = 128, ["screen_inches"] = 6.1m, ["battery_mah"] = 4200, ["main_camera_mp"] = 50 },
            new() { }),

        new(
            "monitors", "Vertex View 27", "Vertex", "VV27-QHD", 12000m,
            "27-inch QHD monitor with a high refresh rate.",
            new() { ["screen_inches"] = 27, ["resolution_width"] = 2560, ["refresh_hz"] = 165 },
            new() { }),

        new(
            "headphones", "Falcon Buds Pro", "Falcon", "FB-PRO", 4500m,
            "Wireless earbuds with active noise cancelling.",
            new() { ["driver_mm"] = 11, ["battery_hours"] = 30 },
            new() { ["noise_cancelling"] = "true" }),

        // ---- Washing machines ----
        new(
            "washing_machines", "CleanMax Pro 8", "CleanMax", "CM-PRO8", 7500m,
            "Front-loading washing machine with a large drum and fast 45-minute cycle.",
            new() { ["capacity_kg"] = 8, ["spin_speed_rpm"] = 1400, ["wash_cycle_minutes"] = 45, ["noise_db"] = 52, ["water_consumption_l"] = 49 },
            new() { ["energy_class"] = "A++", ["steam_wash"] = "true", ["wifi_enabled"] = "false" }),

        new(
            "washing_machines", "QuietWash 7", "QuietWash", "QW-7S", 5900m,
            "Top-loading machine with a focus on quiet operation and standard cycles.",
            new() { ["capacity_kg"] = 7, ["spin_speed_rpm"] = 1200, ["wash_cycle_minutes"] = 65, ["noise_db"] = 45, ["water_consumption_l"] = 55 },
            new() { ["energy_class"] = "A+", ["steam_wash"] = "false", ["wifi_enabled"] = "false" }),

        new(
            "washing_machines", "SmartWash Connect 9", "SmartWash", "SW-C9", 11000m,
            "Smart 9 kg front-loader with Wi-Fi and a 30-minute quick-wash cycle.",
            new() { ["capacity_kg"] = 9, ["spin_speed_rpm"] = 1600, ["wash_cycle_minutes"] = 30, ["noise_db"] = 56, ["water_consumption_l"] = 44 },
            new() { ["energy_class"] = "A+++", ["steam_wash"] = "true", ["wifi_enabled"] = "true" }),

        // ---- Clothing ----
        new(
            "clothing", "Urban Cotton Tee", "UrbanWear", "UW-TEE-L", 350m,
            "Lightweight 180 g/m² 100% cotton T-shirt for everyday wear.",
            new() { ["weight_grams"] = 180 },
            new() { ["material"] = "100% Cotton", ["gender"] = "Men", ["season"] = "All-season", ["size"] = "L" }),

        new(
            "clothing", "Winter Fleece Jacket", "NorthStyle", "NS-FLJ-L", 1200m,
            "Heavy 350 g/m² fleece jacket for cold weather.",
            new() { ["weight_grams"] = 350 },
            new() { ["material"] = "Polyester Fleece", ["gender"] = "Men", ["season"] = "Winter", ["size"] = "L" }),

        new(
            "clothing", "Light Summer Blouse", "SummerLine", "SL-BLS-S", 450m,
            "Airy 120 g/m² chiffon blouse, ideal for warm weather.",
            new() { ["weight_grams"] = 120 },
            new() { ["material"] = "Chiffon", ["gender"] = "Women", ["season"] = "Summer", ["size"] = "S" }),

        // ---- Tablets ----
        new(
            "tablets", "StudyTab 11", "Falcon", "ST11-128", 8500m,
            "11-inch 128 GB tablet for study and everyday productivity.",
            new() { ["screen_inches"] = 11, ["ram_gb"] = 8, ["storage_gb"] = 128, ["battery_mah"] = 8000, ["weight_g"] = 490 },
            new() { }),

        new(
            "tablets", "CreatorTab 12", "Nexus", "CT12-256", 14500m,
            "12-inch 256 GB tablet with a high-capacity battery.",
            new() { ["screen_inches"] = 12, ["ram_gb"] = 12, ["storage_gb"] = 256, ["battery_mah"] = 10000, ["weight_g"] = 580 },
            new() { }),

        // ---- Furniture ----
        new(
            "furniture", "North Oak Desk", "NorthStyle", "NOD-120", 6200m,
            "Solid 120 cm oak-look study desk with a 80 kg rated load.",
            new() { ["width_cm"] = 120, ["depth_cm"] = 60, ["height_cm"] = 75, ["weight_capacity_kg"] = 80 },
            new() { ["material"] = "Oak-look engineered wood", ["assembly_required"] = "true" }),

        new(
            "furniture", "Comfort Lounge Chair", "HomeForm", "CLC-MID", 4800m,
            "Mid-height lounge chair with a 110 kg rated load.",
            new() { ["width_cm"] = 72, ["depth_cm"] = 78, ["height_cm"] = 82, ["weight_capacity_kg"] = 110 },
            new() { ["material"] = "Fabric", ["assembly_required"] = "false" }),

        // ---- Beauty / personal care ----
        new(
            "beauty", "Daily Mineral SPF 50", "PureLine", "PM-SPF50", 420m,
            "50 ml fragrance-free mineral sunscreen for sensitive skin.",
            new() { ["volume_ml"] = 50, ["spf"] = 50 },
            new() { ["skin_type"] = "Sensitive", ["fragrance_free"] = "true", ["cruelty_free"] = "true" }),

        new(
            "beauty", "Balance Gel Moisturizer", "PureLine", "BGM-75", 360m,
            "75 ml light gel moisturizer for combination and oily skin.",
            new() { ["volume_ml"] = 75 },
            new() { ["skin_type"] = "Combination", ["fragrance_free"] = "true", ["cruelty_free"] = "true" })
    ];

    public static async Task SeedAsync(TechWiseDbContext context, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var source = await context.ProductSources
            .FirstOrDefaultAsync(item => item.SourceReference == DemoSourceReference, cancellationToken)
            .ConfigureAwait(false);

        if (source is null)
        {
            source = new ProductSource
            {
                SourceTypeCode = "DemoDataset",
                SourceReference = DemoSourceReference,
                PublisherName = "TechWise development seed",
                RetrievedAt = now
            };

            context.ProductSources.Add(source);
        }

        var categories = await context.Categories
            .ToDictionaryAsync(category => category.CategoryCode, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        var attributes = await context.AttributeDefinitions
            .Select(attribute => new { attribute.AttributeDefinitionId, attribute.PrimaryCategoryId, attribute.AttributeCode })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var demo in Products.Concat(GeneratedProducts))
        {
            if (!categories.TryGetValue(demo.CategoryCode, out var category))
            {
                continue;
            }

            var exists = await context.Products.AnyAsync(
                product => product.BrandReference == demo.Brand
                           && product.ModelNumber == demo.Model
                           && product.CategoryId == category.CategoryId,
                cancellationToken).ConfigureAwait(false);

            if (exists)
            {
                continue;
            }

            var product = new Product
            {
                Name = demo.Name,
                BrandReference = demo.Brand,
                ModelNumber = demo.Model,
                CategoryId = category.CategoryId,
                Description = demo.Description,
                ReferencePrice = demo.Price,
                StatusCode = ProductStatusCodeCodes.Published,
                CreatedAt = now,
                UpdatedAt = now
            };

            context.Products.Add(product);

            foreach (var (attributeCode, value) in demo.NumericFacts)
            {
                AddFact(product, attributeCode, numeric: value, text: null);
            }

            foreach (var (attributeCode, value) in demo.TextFacts)
            {
                AddFact(product, attributeCode, numeric: null, text: value);
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await DemoCompatibilitySeeder.SeedAsync(context, now, cancellationToken).ConfigureAwait(false);

        void AddFact(Product product, string attributeCode, decimal? numeric, string? text)
        {
            var definition = attributes.FirstOrDefault(attribute =>
                attribute.PrimaryCategoryId == product.CategoryId
                && string.Equals(attribute.AttributeCode, attributeCode, StringComparison.Ordinal));

            context.ProductFacts.Add(new ProductFact
            {
                ProductId = product.ProductId,
                AttributeDefinitionId = definition?.AttributeDefinitionId,
                FactName = attributeCode,
                NumericValue = numeric,
                TextValue = text,
                NormalizedValue = AttributeValueNormalizer.ForFact(text, null),
                ProducerTypeCode = ProducerTypeCodes.Unknown,
                PrimarySource = source,
                ConfidenceLevelCode = ConfidenceLevelCodes.Unknown,
                VerificationStatusCode = VerificationStatusCodes.Unverified,
                IsUnsourced = false,
                RecordedAt = now
            });
        }
    }
}
