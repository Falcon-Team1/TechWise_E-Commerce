namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Additional demonstration catalogue entries.
/// <para>
/// These exist so the shopping experience can be evaluated with a realistic volume of products
/// across every category. They are still demo data: every fact is written by
/// <see cref="DemoCatalogueSeeder.SeedAsync"/> against the shared <c>DemoDataset</c> source with
/// <c>Unverified</c> verification and <c>Unknown</c> confidence, and the API labels them as such.
/// They are not manufacturer claims and must not be presented as verified product truth.
/// </para>
/// </summary>
public static partial class DemoCatalogueSeeder
{
    private static readonly DemoProduct[] GeneratedProducts = BuildGeneratedProducts();

    private static DemoProduct[] BuildGeneratedProducts()
    {
        var products = new List<DemoProduct>();

        // ------------------------------------------------------------------ laptops
        products.AddRange(new[]
        {
            Laptop("Orion Blade 14", "Orion", "OB14-4070", 44900m, "14-inch gaming laptop with a high-refresh display.",
                16, 1024, 4070, 14m, 2880, 120, 72, 1.5m, "NVIDIA GeForce RTX 4070", "Intel Core i7-13700H"),
            Laptop("Aero Book 13", "Aero", "AB13-1235", 23900m, "Thin 13-inch ultrabook for everyday work.",
                8, 256, 0, 13.3m, 1920, 60, 48, 1.1m, "Intel Iris Xe Graphics", "Intel Core i5-1235U"),
            Laptop("Falcon Strike 17", "Falcon", "FS17-4080", 52900m, "17-inch desktop replacement with 32 GB memory.",
                32, 1024, 4080, 17.3m, 2560, 240, 99, 2.9m, "NVIDIA GeForce RTX 4080", "Intel Core i9-13900HX"),
            Laptop("Nexus Pro 14", "Nexus", "NP14-4060", 38900m, "14-inch creator laptop with a sharp panel.",
                16, 512, 4060, 14m, 2880, 120, 75, 1.6m, "NVIDIA GeForce RTX 4060", "Intel Core i7-13620H"),
            Laptop("Vertex Elite 15", "Vertex", "VE15-3050", 27900m, "15-inch all-round laptop with a dedicated GPU.",
                16, 512, 3050, 15.6m, 1920, 144, 56, 2.0m, "NVIDIA GeForce RTX 3050", "AMD Ryzen 5 7640HS"),
            Laptop("Orion Creator 16", "Orion", "OC16-4070", 58900m, "16-inch 4K creator laptop for colour work.",
                32, 2048, 4070, 16m, 3840, 60, 90, 2.4m, "NVIDIA GeForce RTX 4070", "Intel Core i9-13980HX"),
            Laptop("Aero Air 15", "Aero", "AA15-1335", 21900m, "Light 15-inch laptop with integrated graphics.",
                16, 512, 0, 15.6m, 1920, 60, 50, 1.4m, "Intel Iris Xe Graphics", "Intel Core i5-1335U"),
            Laptop("Falcon Study 14", "Falcon", "FS14-1215", 14900m, "Entry-level 14-inch laptop for study.",
                8, 256, 0, 14m, 1920, 60, 41, 1.3m, "Intel UHD Graphics", "Intel Core i3-1215U"),
            Laptop("Nexus Work 15", "Nexus", "NW15-7530", 18900m, "15-inch office laptop with a full-size keyboard.",
                8, 512, 0, 15.6m, 1920, 60, 45, 1.6m, "AMD Radeon Graphics", "AMD Ryzen 5 7530U"),
            Laptop("Vertex Ultra 13", "Vertex", "VU13-1355", 32900m, "Premium 13-inch ultrabook with a 2.8K panel.",
                16, 1024, 0, 13.3m, 2880, 90, 60, 1.2m, "Intel Iris Xe Graphics", "Intel Core i7-1355U")
        });

        // --------------------------------------------------------------- smartphones
        products.AddRange(new[]
        {
            Phone("Falcon X9 Pro", "Falcon", "FX9P-512", 42900m, "Large flagship with a high-resolution camera.", 12, 512, 6.8m, 5200, 200),
            Phone("Nexus Nova 6", "Nexus", "NN6-256", 21900m, "Mid-range phone with a balanced battery and camera.", 8, 256, 6.4m, 5000, 64),
            Phone("Vertex V5", "Vertex", "V5-128", 12900m, "Compact everyday smartphone.", 6, 128, 6.1m, 4300, 48),
            Phone("Orion One", "Orion", "OO-256", 26400m, "Metal-frame phone with fast charging.", 12, 256, 6.5m, 4800, 108),
            Phone("Aero Lite", "Aero", "AL-64", 6900m, "Entry-level phone for calls and messaging.", 4, 64, 6.2m, 4000, 13),
            Phone("Falcon X8", "Falcon", "FX8-256", 24900m, "Previous-generation flagship still in the catalogue.", 8, 256, 6.7m, 4600, 108),
            Phone("Nexus Nova 4", "Nexus", "NN4-128", 9900m, "Affordable phone with a large display.", 6, 128, 6.6m, 5000, 50),
            Phone("Vertex V6 Pro", "Vertex", "V6P-512", 36900m, "High-end phone with a 512 GB storage option.", 12, 512, 6.7m, 5000, 108)
        });

        // ------------------------------------------------------------------- tablets
        products.AddRange(new[]
        {
            Tablet("StudyTab 10", "Falcon", "ST10-64", 5400m, "10-inch tablet for reading and notes.", 10m, 4, 64, 7000, 430),
            Tablet("CreatorTab 13", "Nexus", "CT13-512", 22900m, "13-inch tablet for drawing and editing.", 13m, 12, 512, 11000, 650),
            Tablet("Falcon Tab Air", "Falcon", "FTA-128", 12900m, "Light 11-inch tablet with an all-day battery.", 11m, 8, 128, 8500, 470),
            Tablet("Nexus Slate 11", "Nexus", "NS11-256", 15900m, "11-inch tablet with 256 GB storage.", 11m, 8, 256, 9000, 510),
            Tablet("Vertex Pad 12", "Vertex", "VP12-128", 11400m, "12-inch media tablet.", 12m, 6, 128, 9500, 560),
            Tablet("Orion Tab 8", "Orion", "OT8-64", 4300m, "Small 8-inch tablet for travel.", 8m, 4, 64, 5100, 320)
        });

        // ------------------------------------------------------------------ monitors
        products.AddRange(new[]
        {
            Monitor("Vertex View 24", "Vertex", "VV24-FHD", 5900m, "24-inch 1080p office monitor.", 24m, 1920, 75),
            Monitor("Falcon Ultra 27", "Falcon", "FU27-4K", 19900m, "27-inch 4K monitor for detailed work.", 27m, 3840, 60),
            Monitor("Nexus Wide 34", "Nexus", "NW34-UW", 27900m, "34-inch ultrawide monitor with a high refresh rate.", 34m, 3440, 144),
            Monitor("Orion Office 22", "Orion", "OO22-FHD", 3900m, "22-inch budget office monitor.", 22m, 1920, 60),
            Monitor("Aero Pro 32", "Aero", "AP32-QHD", 17900m, "32-inch QHD monitor for mixed use.", 32m, 2560, 75),
            Monitor("Vertex View 27 4K", "Vertex", "VV27-4K", 22900m, "27-inch 4K display with a slim bezel.", 27m, 3840, 60)
        });

        // ---------------------------------------------------------------- headphones
        products.AddRange(new[]
        {
            Headphones("Falcon Buds Air", "Falcon", "FBA-ANC", 3900m, "Wireless earbuds with noise cancelling.", 10, 24, true),
            Headphones("Nexus Sound Max", "Nexus", "NSM-700", 8900m, "Over-ear headphones with long battery life.", 40, 60, true),
            Headphones("Vertex Studio 40", "Vertex", "VS40", 6400m, "Wired-style studio headphones for monitoring.", 40, null, false),
            Headphones("Orion Quiet 700", "Orion", "OQ700", 11900m, "Over-ear travel headphones with noise cancelling.", 42, 45, true),
            Headphones("Aero Beats 20", "Aero", "AB20", 1900m, "Affordable earbuds for everyday listening.", 10, 18, false),
            Headphones("Falcon Buds Lite", "Falcon", "FBL", 1500m, "Compact earbuds with a charging case.", 8, 16, false)
        });

        // ----------------------------------------------------------- washing machines
        products.AddRange(new[]
        {
            Washer("CleanMax 6", "CleanMax", "CM-6", 4700m, "6 kg front-loader for small households.", 6, 1200, 55, 51, 48, "A+", true, false),
            Washer("QuietWash 9", "QuietWash", "QW-9S", 8300m, "9 kg machine tuned for quiet operation.", 9, 1400, 60, 44, 50, "A++", false, false),
            Washer("SmartWash 7", "SmartWash", "SW-C7", 7900m, "7 kg connected washer with app control.", 7, 1300, 38, 53, 45, "A+++", true, true),
            Washer("CleanMax Compact 5", "CleanMax", "CM-C5", 3600m, "Compact 5 kg washer for apartments.", 5, 1000, 45, 50, 42, "A+", false, false),
            Washer("PowerWash 10", "PowerWash", "PW-10", 12900m, "10 kg machine for large households.", 10, 1600, 70, 57, 58, "A++", true, true),
            Washer("EcoWash 8", "EcoWash", "EW-8", 9900m, "8 kg washer designed around water efficiency.", 8, 1400, 50, 49, 40, "A+++", true, true)
        });

        // ------------------------------------------------------------------ clothing
        products.AddRange(new[]
        {
            Clothing("Everyday Crew Tee", "UrbanWear", "UW-CREW", 290m, "Mid-weight cotton crew-neck T-shirt.", 180, "100% Cotton", "Unisex", "All-season", "M", "White"),
            Clothing("Weekend Hoodie", "UrbanWear", "UW-HOOD", 890m, "Brushed fleece hoodie for cool days.", 320, "Cotton Blend", "Unisex", "Autumn", "L", "Grey"),
            Clothing("Slim Denim Jeans", "DenimWorks", "DW-SLIM", 1150m, "Stretch denim jeans with a slim cut.", 400, "98% Cotton, 2% Elastane", "Men", "All-season", "32", "Indigo"),
            Clothing("Floral Midi Dress", "SummerLine", "SL-MIDI", 1290m, "Light midi dress for warm weather.", 150, "Viscose", "Women", "Summer", "M", "Floral"),
            Clothing("Oxford Office Shirt", "NorthStyle", "NS-OXF", 950m, "Button-down shirt for the office.", 210, "Cotton Oxford", "Men", "All-season", "L", "Blue"),
            Clothing("Puffer Winter Jacket", "NorthStyle", "NS-PUF", 2490m, "Insulated jacket for cold weather.", 620, "Polyester", "Unisex", "Winter", "XL", "Black"),
            Clothing("Performance Running Tee", "ActiveLine", "AL-RUN", 520m, "Breathable running top.", 130, "Recycled Polyester", "Unisex", "All-season", "M", "Green"),
            Clothing("Knitted Blazer", "NorthStyle", "NS-BLZ", 2190m, "Smart knitted blazer for work.", 480, "Wool Blend", "Women", "Autumn", "S", "Navy")
        });

        // ----------------------------------------------------------------- furniture
        products.AddRange(new[]
        {
            Furniture("Studio Desk 100", "HomeForm", "HF-D100", 4200m, "Compact desk for a small workspace.", 100, 50, 75, 60, "Engineered wood", true),
            Furniture("Ergo Task Chair", "HomeForm", "HF-ERGO", 6900m, "Adjustable task chair with lumbar support.", 66, 66, 110, 120, "Mesh and plastic", true),
            Furniture("Oak Bookshelf 5", "NorthStyle", "NS-BS5", 5400m, "Five-shelf bookcase.", 80, 30, 180, 40, "Oak-look engineered wood", true),
            Furniture("Platform Bed Frame", "HomeForm", "HF-BEDQ", 8900m, "Queen-size platform bed frame.", 160, 210, 35, 250, "Wood", true),
            Furniture("Lounge Coffee Table", "HomeForm", "HF-CT", 3200m, "Low coffee table for living rooms.", 110, 60, 42, 50, "Wood and metal", true),
            Furniture("Two-Door Wardrobe", "NorthStyle", "NS-WD2", 9900m, "Wardrobe with two doors and a rail.", 120, 55, 200, 80, "Engineered wood", true)
        });

        // -------------------------------------------------------------------- beauty
        products.AddRange(new[]
        {
            Beauty("Gentle Gel Cleanser", "PureLine", "PL-CL150", 380m, "150 ml gel cleanser for daily use.", 150, "Combination", true, true, null),
            Beauty("Hydrating Serum", "PureLine", "PL-HS30", 720m, "30 ml hydrating serum.", 30, "Dry", true, true, null),
            Beauty("Daily Body Lotion", "PureLine", "PL-BL250", 340m, "250 ml body lotion.", 250, "Normal", true, true, null),
            Beauty("Repair Shampoo", "PureLine", "PL-SH300", 290m, "300 ml shampoo for frequent washing.", 300, "Normal", false, true, null),
            Beauty("Mineral Sunscreen SPF30", "PureLine", "PL-SPF30", 460m, "50 ml mineral sunscreen.", 50, "Sensitive", true, true, 30),
            Beauty("Overnight Face Mask", "PureLine", "PL-FM75", 520m, "75 ml overnight mask.", 75, "Dry", true, true, null),
            Beauty("Matte Lip Balm", "PureLine", "PL-LB", 150m, "Moisturising lip balm.", 10, "All", true, true, 15),
            Beauty("Clarifying Toner", "PureLine", "PL-TN200", 410m, "200 ml toner for oily skin.", 200, "Oily", true, true, null)
        });

        return products.ToArray();
    }

    private static DemoProduct Laptop(
        string name, string brand, string model, decimal price, string description,
        decimal ram, decimal storage, decimal gpuTier, decimal screen, decimal resolution,
        decimal refresh, decimal battery, decimal weight, string gpu, string processor) =>
        new("laptops", name, brand, model, price, description,
            new()
            {
                ["ram_gb"] = ram,
                ["storage_gb"] = storage,
                ["gpu_tier"] = gpuTier,
                ["screen_inches"] = screen,
                ["resolution_width"] = resolution,
                ["refresh_hz"] = refresh,
                ["battery_wh"] = battery,
                ["weight_kg"] = weight
            },
            new() { ["gpu"] = gpu, ["processor"] = processor });

    private static DemoProduct Phone(
        string name, string brand, string model, decimal price, string description,
        decimal ram, decimal storage, decimal screen, decimal battery, decimal camera) =>
        new("smartphones", name, brand, model, price, description,
            new()
            {
                ["ram_gb"] = ram,
                ["storage_gb"] = storage,
                ["screen_inches"] = screen,
                ["battery_mah"] = battery,
                ["main_camera_mp"] = camera
            },
            new());

    private static DemoProduct Tablet(
        string name, string brand, string model, decimal price, string description,
        decimal screen, decimal ram, decimal storage, decimal battery, decimal weight) =>
        new("tablets", name, brand, model, price, description,
            new()
            {
                ["screen_inches"] = screen,
                ["ram_gb"] = ram,
                ["storage_gb"] = storage,
                ["battery_mah"] = battery,
                ["weight_g"] = weight
            },
            new());

    private static DemoProduct Monitor(
        string name, string brand, string model, decimal price, string description,
        decimal screen, decimal resolution, decimal refresh) =>
        new("monitors", name, brand, model, price, description,
            new()
            {
                ["screen_inches"] = screen,
                ["resolution_width"] = resolution,
                ["refresh_hz"] = refresh
            },
            new());

    private static DemoProduct Headphones(
        string name, string brand, string model, decimal price, string description,
        decimal driver, decimal? batteryHours, bool noiseCancelling)
    {
        var numeric = new Dictionary<string, decimal> { ["driver_mm"] = driver };

        if (batteryHours is { } hours)
        {
            numeric["battery_hours"] = hours;
        }

        return new("headphones", name, brand, model, price, description, numeric,
            new() { ["noise_cancelling"] = noiseCancelling ? "true" : "false" });
    }

    private static DemoProduct Washer(
        string name, string brand, string model, decimal price, string description,
        decimal capacity, decimal spin, decimal cycle, decimal noise, decimal water,
        string energyClass, bool steam, bool wifi) =>
        new("washing_machines", name, brand, model, price, description,
            new()
            {
                ["capacity_kg"] = capacity,
                ["spin_speed_rpm"] = spin,
                ["wash_cycle_minutes"] = cycle,
                ["noise_db"] = noise,
                ["water_consumption_l"] = water
            },
            new()
            {
                ["energy_class"] = energyClass,
                ["steam_wash"] = steam ? "true" : "false",
                ["wifi_enabled"] = wifi ? "true" : "false"
            });

    private static DemoProduct Clothing(
        string name, string brand, string model, decimal price, string description,
        decimal weightGrams, string material, string gender, string season, string size, string colour) =>
        new("clothing", name, brand, model, price, description,
            new() { ["weight_grams"] = weightGrams },
            new()
            {
                ["material"] = material,
                ["gender"] = gender,
                ["season"] = season,
                ["size"] = size,
                ["color"] = colour
            });

    private static DemoProduct Furniture(
        string name, string brand, string model, decimal price, string description,
        decimal width, decimal depth, decimal height, decimal capacity, string material, bool assembly) =>
        new("furniture", name, brand, model, price, description,
            new()
            {
                ["width_cm"] = width,
                ["depth_cm"] = depth,
                ["height_cm"] = height,
                ["weight_capacity_kg"] = capacity
            },
            new()
            {
                ["material"] = material,
                ["assembly_required"] = assembly ? "true" : "false"
            });

    private static DemoProduct Beauty(
        string name, string brand, string model, decimal price, string description,
        decimal volume, string skinType, bool fragranceFree, bool crueltyFree, decimal? spf)
    {
        var numeric = new Dictionary<string, decimal> { ["volume_ml"] = volume };

        if (spf is { } value)
        {
            numeric["spf"] = value;
        }

        return new("beauty", name, brand, model, price, description, numeric,
            new()
            {
                ["skin_type"] = skinType,
                ["fragrance_free"] = fragranceFree ? "true" : "false",
                ["cruelty_free"] = crueltyFree ? "true" : "false"
            });
    }
}
