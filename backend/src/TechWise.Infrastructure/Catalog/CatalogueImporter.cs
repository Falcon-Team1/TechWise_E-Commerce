using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Catalog;

/// <summary>
/// Imports the reviewed scraper bundle into the real catalogue.
/// <para>
/// The bundle is produced by <c>scrapper/normalize_catalogue.py</c>, which only emits products it
/// could verify (name, taxonomy category, currency price, and at least one downloaded image). This
/// importer never invents a value: each fact and image keeps the retailer page it came from, facts
/// are marked <c>SourceAttributed</c> rather than <c>PlatformVerified</c>, and a product with no
/// trustworthy image keeps an honest no-image state.
/// </para>
/// <para>Re-running the import updates the same products instead of duplicating them.</para>
/// <para>
/// New bundles must give every fact an explicit <c>attributeKey</c>. The display-name fallback is
/// available only when a bundle opts into it with <c>allowDisplayNameAttributeMatching: true</c>, so
/// the one reviewed electronics bundle keeps working while future bundles cannot silently attach a
/// fact to the wrong definition.
/// </para>
/// </summary>
public sealed class CatalogueImporter(TechWiseDbContext context, ILogger<CatalogueImporter>? logger = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<CatalogueImportResult> ImportAsync(
        string bundlePath,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bundlePath);

        if (!File.Exists(bundlePath))
        {
            return new CatalogueImportResult(0, 0, 0, [$"Import bundle not found: {bundlePath}"]);
        }

        await using var stream = File.OpenRead(bundlePath);
        var bundle = await JsonSerializer
            .DeserializeAsync<CatalogueBundle>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false);

        if (bundle is null || bundle.Products.Count == 0)
        {
            return new CatalogueImportResult(0, 0, 0, ["Import bundle contains no products."]);
        }

        var categories = await context.Categories
            .ToDictionaryAsync(category => category.CategoryCode, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        var attributes = await context.AttributeDefinitions
            .Select(attribute => new
            {
                attribute.AttributeDefinitionId,
                attribute.PrimaryCategoryId,
                attribute.AttributeCode,
                attribute.DisplayName
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var suppliers = await context.Suppliers
            .ToDictionaryAsync(supplier => supplier.SupplierCode, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        var created = 0;
        var updated = 0;
        var skipped = 0;
        var messages = new List<string>();

        foreach (var item in bundle.Products)
        {
            var problem = Validate(item, categories, bundle.AllowDisplayNameAttributeMatching);
            if (problem is not null)
            {
                skipped++;
                messages.Add($"Skipped {item.Name ?? "(unnamed)"}: {problem}");
                continue;
            }

            var category = categories[item.CategoryCode!];
            var brand = item.Brand!.Trim();
            var model = string.IsNullOrWhiteSpace(item.ModelNumber) ? null : item.ModelNumber.Trim();

            var product = await FindExistingAsync(category.CategoryId, brand, model, item.Name!, cancellationToken)
                .ConfigureAwait(false);

            if (product is null)
            {
                product = new Product
                {
                    Name = item.Name!.Trim(),
                    BrandReference = brand,
                    ModelNumber = model ?? string.Empty,
                    CategoryId = category.CategoryId,
                    StatusCode = ProductStatusCodeCodes.Published,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                context.Products.Add(product);
                created++;
            }
            else
            {
                product.UpdatedAt = now;
                updated++;
            }

            product.Description = Clean(item.Description) ?? product.Description;
            product.ReferencePrice = item.Price;
            product.CurrencyCode = item.Currency!.Trim().ToUpperInvariant();

            await RecordOfferAsync(
                product,
                item,
                suppliers,
                now,
                cancellationToken).ConfigureAwait(false);

            var source = await context.ProductSources
                .FirstOrDefaultAsync(
                    candidate => candidate.SourceReference == item.SourceUrl,
                    cancellationToken)
                .ConfigureAwait(false);

            if (source is null)
            {
                source = new ProductSource
                {
                    SourceTypeCode = ProductSourceTypeCodes.Retailer,
                    SourceReference = item.SourceUrl!,
                    PublisherName = item.SourceName ?? "Retailer product page",
                    RetrievedAt = now,
                    Url = item.SourceUrl
                };
                context.ProductSources.Add(source);
            }

            // Facts and images are re-derived from the same source on every run, so remove the
            // previous copies instead of accumulating duplicates.
            var staleFacts = await context.ProductFacts
                .Where(fact => fact.ProductId == product.ProductId && fact.PrimarySourceId == source.ProductSourceId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            context.ProductFacts.RemoveRange(staleFacts);

            var staleImages = await context.ProductImages
                .Where(image => image.ProductId == product.ProductId
                                && (image.SourceReference == item.SourceUrl || image.LicenseCode == RetailerImageLicense))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            context.ProductImages.RemoveRange(staleImages);

            var usedLegacyNameMatching = false;
            foreach (var fact in item.Facts)
            {
                var factName = Clean(fact.Name);
                var attributeKey = fact.ResolvedAttributeKey;
                var definition = attributeKey is not null
                    ? attributes.FirstOrDefault(attribute =>
                        attribute.PrimaryCategoryId == category.CategoryId
                        && string.Equals(attribute.AttributeCode, attributeKey, StringComparison.Ordinal))
                    : attributes.FirstOrDefault(attribute =>
                        attribute.PrimaryCategoryId == category.CategoryId
                        && string.Equals(
                            attribute.DisplayName,
                            factName,
                            StringComparison.OrdinalIgnoreCase));

                if (attributeKey is null && definition is not null)
                {
                    usedLegacyNameMatching = true;
                    logger?.LogWarning(
                        "Legacy display-name attribute matching linked fact '{FactName}' on '{Product}' to attribute '{AttributeCode}'. Add an explicit attributeKey to the bundle.",
                        factName ?? "(unnamed)",
                        item.Name,
                        definition.AttributeCode);
                }

                var textValue = fact.ValueType == "text" ? Clean(fact.TextValue) : null;
                var booleanValue = fact.ValueType == "boolean" ? fact.BooleanValue : null;

                context.ProductFacts.Add(new ProductFact
                {
                    ProductId = product.ProductId,
                    AttributeDefinitionId = definition?.AttributeDefinitionId,
                    FactName = Clean(definition?.DisplayName ?? fact.Name) ?? attributeKey ?? "Specification",
                    NumericValue = fact.ValueType == "number" ? fact.NumericValue : null,
                    TextValue = textValue,
                    BooleanValue = booleanValue,
                    NormalizedValue = AttributeValueNormalizer.ForFact(textValue, booleanValue),
                    UnitCode = Clean(fact.UnitCode),
                    ProducerTypeCode = ProducerTypeCodes.Retailer,
                    PrimarySourceId = source.ProductSourceId,
                    ConfidenceLevelCode = ConfidenceLevelCodes.Medium,
                    VerificationStatusCode = VerificationStatusCodes.SourceAttributed,
                    IsUnsourced = false,
                    RecordedAt = now
                });
            }

            if (usedLegacyNameMatching)
            {
                messages.Add(
                    $"Product '{item.Name}' used legacy display-name attribute matching. Add an explicit attributeKey to every fact in the bundle.");
            }

            var displayOrder = 0;
            foreach (var image in item.Images)
            {
                context.ProductImages.Add(new ProductImage
                {
                    ProductId = product.ProductId,
                    ImageUrl = image.Url!,
                    AltText = Clean(image.AltText) ?? item.Name!.Trim(),
                    Caption = Clean(image.Caption),
                    SourceReference = Clean(image.PageUrl) ?? item.SourceUrl,
                    LicenseCode = Clean(image.LicenseCode) ?? RetailerImageLicense,
                    IsIllustrative = false,
                    DisplayOrder = displayOrder++
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new CatalogueImportResult(created, updated, skipped, messages);
    }

    private const string RetailerImageLicense = "RetailerListingReference";

    /// <summary>
    /// Records the retailer page as one observed offer. The bundle does not state stock or item
    /// condition, so both stay explicit unknowns instead of being guessed. The price, currency,
    /// source URL, variant identity, and observation time come from the reviewed bundle.
    /// </summary>
    private async Task RecordOfferAsync(
        Product product,
        CatalogueItem item,
        IDictionary<string, Supplier> suppliers,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(item.SourceUrl))
        {
            return;
        }

        var (code, name, homepage) = DescribeSupplier(item.SourceUrl);

        if (!suppliers.TryGetValue(code, out var supplier))
        {
            supplier = new Supplier
            {
                SupplierCode = code,
                DisplayName = name,
                HomepageUrl = homepage,
                IsInternal = false,
                CreatedAt = now,
                UpdatedAt = now
            };
            suppliers[code] = supplier;
            context.Suppliers.Add(supplier);
        }

        var supplierOfferId = item.SourceUrl.Length <= 300
            ? item.SourceUrl
            : item.SourceUrl[..300];

        var offer = await context.ProductOffers
            .FirstOrDefaultAsync(
                candidate => candidate.SupplierId == supplier.SupplierId
                             && candidate.SupplierOfferId == supplierOfferId,
                cancellationToken)
            .ConfigureAwait(false);

        if (offer is null)
        {
            offer = new ProductOffer
            {
                ProductId = product.ProductId,
                SupplierId = supplier.SupplierId,
                SupplierOfferId = supplierOfferId,
                CreatedAt = now
            };
            context.ProductOffers.Add(offer);
        }

        var variant = (item.ModelNumber ?? item.Name ?? product.ProductId.ToString()).Trim();
        offer.VariantKey = variant.Length <= 200 ? variant : variant[..200];
        offer.ConditionCode = OfferConditionCodes.Unknown;
        offer.AvailabilityCode = OfferAvailabilityCodes.Unknown;
        offer.NativePrice = item.Price!.Value;
        offer.CurrencyCode = item.Currency!.Trim().ToUpperInvariant();
        offer.ShippingAmount = null;
        offer.SourceUrl = item.SourceUrl.Length <= 1000 ? item.SourceUrl : item.SourceUrl[..1000];
        offer.ObservedAt = DateTimeOffset.TryParse(
            item.RetrievedAt,
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal,
            out var observed)
            ? observed
            : now;
        offer.IsPurchasableInternally = false;
        offer.UpdatedAt = now;
    }

    private static (string Code, string Name, string Homepage) DescribeSupplier(string sourceUrl)
    {
        var host = Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri)
            ? uri.Host.ToLowerInvariant()
            : "unknown";

        if (host.EndsWith("scan.co.uk", StringComparison.Ordinal))
        {
            return ("scan", "SCAN Computers", "https://www.scan.co.uk");
        }

        var bare = host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
        var code = bare.Split('.')[0];

        return (code, bare, $"https://{bare}");
    }

    private Task<Product?> FindExistingAsync(
        Guid categoryId,
        string brand,
        string? model,
        string name,
        CancellationToken cancellationToken) =>
        model is null
            ? context.Products.FirstOrDefaultAsync(
                product => product.CategoryId == categoryId
                           && product.BrandReference == brand
                           && product.Name == name,
                cancellationToken)
            : context.Products.FirstOrDefaultAsync(
                product => product.CategoryId == categoryId
                           && product.BrandReference == brand
                           && product.ModelNumber == model,
                cancellationToken);

    private static string? Validate(
        CatalogueItem item,
        IReadOnlyDictionary<string, Category> categories,
        bool allowDisplayNameAttributeMatching)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
        {
            return "missing name";
        }

        if (string.IsNullOrWhiteSpace(item.Brand))
        {
            return "missing brand";
        }

        if (string.IsNullOrWhiteSpace(item.CategoryCode) || !categories.ContainsKey(item.CategoryCode))
        {
            return $"unknown category '{item.CategoryCode}'";
        }

        if (item.Price is null || item.Price <= 0)
        {
            return "missing or non-positive price";
        }

        if (string.IsNullOrWhiteSpace(item.Currency) || item.Currency.Trim().Length != 3)
        {
            return "missing currency";
        }

        if (string.IsNullOrWhiteSpace(item.SourceUrl))
        {
            return "missing source URL";
        }

        if (!allowDisplayNameAttributeMatching)
        {
            foreach (var fact in item.Facts)
            {
                if (string.IsNullOrWhiteSpace(fact.AttributeKey))
                {
                    return $"fact '{fact.Name ?? "(unnamed)"}' is missing attributeKey";
                }
            }
        }

        foreach (var image in item.Images)
        {
            if (string.IsNullOrWhiteSpace(image.Url)
                || !image.Url.StartsWith("/catalogue/", StringComparison.Ordinal))
            {
                return "image is not a locally stored catalogue asset";
            }
        }

        return null;
    }

    private static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // Upstream pages occasionally publish a literal U+FFFD where a typographic mark or the
        // registered-trademark sign was lost. Dropping the artefact is honest; inventing the
        // missing character would not be.
        var cleaned = value
            .Replace("\uFFFD", string.Empty, StringComparison.Ordinal)
            .Trim();

        return cleaned.Length == 0 ? null : cleaned;
    }
}

public sealed record CatalogueImportResult(
    int Created,
    int Updated,
    int Skipped,
    IReadOnlyList<string> Messages);

public sealed class CatalogueBundle
{
    /// <summary>
    /// Opt-in escape hatch for the one reviewed electronics bundle written before attribute keys were
    /// mandatory. New bundles must leave this false and give every fact an explicit attributeKey.
    /// </summary>
    public bool AllowDisplayNameAttributeMatching { get; set; }

    public List<CatalogueItem> Products { get; set; } = [];
}

public sealed class CatalogueItem
{
    public string? ExternalKey { get; set; }
    public string? SourceName { get; set; }
    public string? SourceUrl { get; set; }
    public string? RetrievedAt { get; set; }
    public string? Name { get; set; }
    public string? Brand { get; set; }
    public string? ModelNumber { get; set; }
    public string? CategoryCode { get; set; }
    public string? Description { get; set; }
    public decimal? Price { get; set; }
    public string? Currency { get; set; }
    public List<CatalogueFact> Facts { get; set; } = [];
    public List<CatalogueImage> Images { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class CatalogueFact
{
    /// <summary>Preferred key for new bundles. Resolves to the category-scoped attribute code.</summary>
    public string? AttributeKey { get; set; }

    /// <summary>Legacy alias used by the reviewed electronics bundle.</summary>
    public string? AttributeCode { get; set; }

    [JsonIgnore]
    public string? ResolvedAttributeKey =>
        string.IsNullOrWhiteSpace(AttributeKey) ? AttributeCode : AttributeKey;

    public string? Name { get; set; }
    public string? ValueType { get; set; }
    public decimal? NumericValue { get; set; }
    public string? TextValue { get; set; }
    public bool? BooleanValue { get; set; }
    public string? UnitCode { get; set; }
    public string? SourceText { get; set; }
}

public sealed class CatalogueImage
{
    public string? Url { get; set; }
    public string? AltText { get; set; }
    public string? PageUrl { get; set; }
    public string? LicenseCode { get; set; }
    public string? Caption { get; set; }
    public bool IsIllustrative { get; set; }
}
