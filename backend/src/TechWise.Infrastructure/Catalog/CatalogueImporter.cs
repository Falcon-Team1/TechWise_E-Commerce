using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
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
/// </summary>
public sealed class CatalogueImporter(TechWiseDbContext context)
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

        var created = 0;
        var updated = 0;
        var skipped = 0;
        var messages = new List<string>();

        foreach (var item in bundle.Products)
        {
            var problem = Validate(item, categories);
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

            foreach (var fact in item.Facts)
            {
                var definition = fact.AttributeCode is null
                    ? null
                    : attributes.FirstOrDefault(attribute =>
                        attribute.PrimaryCategoryId == category.CategoryId
                        && string.Equals(attribute.AttributeCode, fact.AttributeCode, StringComparison.Ordinal));

                context.ProductFacts.Add(new ProductFact
                {
                    ProductId = product.ProductId,
                    AttributeDefinitionId = definition?.AttributeDefinitionId,
                    FactName = Clean(definition?.DisplayName ?? fact.Name) ?? fact.AttributeCode ?? "Specification",
                    NumericValue = fact.ValueType == "number" ? fact.NumericValue : null,
                    TextValue = fact.ValueType == "text" ? Clean(fact.TextValue) : null,
                    BooleanValue = fact.ValueType == "boolean" ? fact.BooleanValue : null,
                    UnitCode = Clean(fact.UnitCode),
                    ProducerTypeCode = ProducerTypeCodes.Retailer,
                    PrimarySourceId = source.ProductSourceId,
                    ConfidenceLevelCode = ConfidenceLevelCodes.Medium,
                    VerificationStatusCode = VerificationStatusCodes.SourceAttributed,
                    IsUnsourced = false,
                    RecordedAt = now
                });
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

    private static string? Validate(CatalogueItem item, IReadOnlyDictionary<string, Category> categories)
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
    public string? AttributeCode { get; set; }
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
