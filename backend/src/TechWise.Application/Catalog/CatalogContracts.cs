namespace TechWise.Application.Catalog;

/// <summary>
/// A generic numeric or boolean constraint on a single product attribute. This enables
/// category-agnostic filtering: any <c>AttributeCode</c> can be constrained regardless of
/// whether it appears in a hard-coded field on <see cref="StructuredRequirements"/>.
/// </summary>
public sealed record AttributeConstraint(
    string AttributeCode,
    decimal? MinValue,
    decimal? MaxValue,
    bool? BooleanValue,
    bool IsInferred,
    string? TextValue = null,
    string? Operator = null);

/// <summary>
/// Structured, backend-validated product requirements. Every field is optional and every field is
/// evaluated by deterministic SQL — never by an AI provider.
/// <para>
/// The <see cref="AttributeConstraints"/> list extends the named fields to cover any product
/// category's attribute vocabulary. Named fields are retained for backwards compatibility and
/// for the most common electronics search patterns; they are merged with the generic list during
/// query execution.
/// </para>
/// </summary>
public sealed record StructuredRequirements
{
    public string? CategoryCode { get; init; }
    public string? Brand { get; init; }

    /// <summary>Free-text filter matched against name, brand and model (catalogue picker).</summary>
    public string? QueryText { get; init; }
    public decimal? MinPrice { get; init; }
    public decimal? MaxPrice { get; init; }

    // ---- Electronics-specific named convenience fields (kept for backward compat) ----
    public decimal? MinRamGb { get; init; }
    public decimal? MinStorageGb { get; init; }
    public decimal? MinGpuTier { get; init; }
    public decimal? MinResolutionWidth { get; init; }
    public decimal? MinRefreshHz { get; init; }
    public decimal? MinBatteryWh { get; init; }
    public decimal? MaxWeightKg { get; init; }
    public bool? RequiresNoiseCancelling { get; init; }

    // ---- Generic attribute constraints (category-agnostic) ----
    /// <summary>
    /// Zero or more constraints on arbitrary attribute codes. Used for categories that have no
    /// named convenience field (washing machines, clothing, furniture, etc.).
    /// The backend validates each code against the live attribute vocabulary before applying it.
    /// </summary>
    public IReadOnlyList<AttributeConstraint> AttributeConstraints { get; init; } = [];

    public bool IsEmpty =>
        CategoryCode is null && Brand is null && string.IsNullOrWhiteSpace(QueryText) && MinPrice is null && MaxPrice is null
        && MinRamGb is null && MinStorageGb is null && MinGpuTier is null
        && MinResolutionWidth is null && MinRefreshHz is null && MinBatteryWh is null
        && MaxWeightKg is null && RequiresNoiseCancelling is null
        && AttributeConstraints.Count == 0;
}

/// <summary>One displayed specification with its provenance label.</summary>
public sealed record SpecValue(
    string AttributeCode,
    string DisplayName,
    string? Value,
    string? Unit,
    string VerificationStatus,
    string ConfidenceLevel,
    bool IsDemoData);

/// <summary>Evidence item metadata linked to a recorded fact.</summary>
public sealed record FactEvidenceSummary(
    Guid EvidenceSubmissionId,
    Guid EvidenceItemId,
    string EvidenceTypeCode,
    string FileName,
    string? StorageReference,
    DateTimeOffset SubmittedAt,
    string ReviewStatus);

/// <summary>The other side of a recorded conflict. Both values remain visible.</summary>
public sealed record FactConflictSummary(
    Guid InformationConflictId,
    Guid ProductFactId,
    Guid OtherFactId,
    string OtherFactName,
    string? OtherValue,
    string? OtherSourceReference,
    string Description,
    string? ResolutionStatusCode,
    DateTimeOffset DetectedAt);

/// <summary>Provenance of a single fact, so the UI can label evidence rather than assert truth.</summary>
public sealed record FactProvenance(
    Guid ProductFactId,
    string FactName,
    string? DisplayName,
    string? Value,
    string ProducerType,
    string VerificationStatus,
    string ConfidenceLevel,
    string? SourceReference,
    string? SourcePublisher,
    bool IsUnsourced,
    bool IsDemoData,
    IReadOnlyList<FactEvidenceSummary> Evidence,
    IReadOnlyList<FactConflictSummary> Conflicts);

public sealed record ReviewSummary(int Count, double? AverageRating);

/// <summary>
/// Catalogue-owned image metadata. <see cref="IsIllustrative"/> is never omitted: a category photo
/// must not be mistaken for a verified photograph of the exact product.
/// </summary>
public sealed record ProductImageSummary(
    Guid ProductImageId,
    string ImageUrl,
    string AltText,
    string? Caption,
    string? SourceReference,
    string? LicenseCode,
    bool IsIllustrative);

public sealed record CategorySummary(
    string CategoryCode,
    string Name,
    int ProductCount);

public sealed record ProductSummary(
    Guid ProductId,
    string Name,
    string Brand,
    string ModelNumber,
    string CategoryCode,
    string CategoryName,
    decimal? ReferencePrice,
    string CurrencyCode,
    IReadOnlyList<SpecValue> KeySpecs,
    ReviewSummary Reviews,
    IReadOnlyList<ProductImageSummary> Images);

public sealed record ProductDetail(
    Guid ProductId,
    string Name,
    string Brand,
    string ModelNumber,
    string CategoryCode,
    string CategoryName,
    string? Description,
    decimal? ReferencePrice,
    string CurrencyCode,
    IReadOnlyList<SpecValue> Specifications,
    IReadOnlyList<FactProvenance> Facts,
    IReadOnlyList<FactProvenance> ConflictingFacts,
    IReadOnlyList<FactConflictSummary> Conflicts,
    ReviewSummary Reviews,
    IReadOnlyList<ProductImageSummary> Images);

public sealed record ProductTruth(
    Guid ProductId,
    string Name,
    string DataQualityNotice,
    IReadOnlyList<FactProvenance> Facts,
    IReadOnlyList<FactConflictSummary> Conflicts);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Total,
    int Page,
    int PageSize);

public sealed record ProductQuery(
    StructuredRequirements Requirements,
    string? Sort = "relevance",
    int Page = 1,
    int PageSize = 20);

public sealed record RankedProduct(ProductSummary Product, double MatchScore, IReadOnlyList<string> MatchReasons);

/// <summary>One selectable value of a text or boolean facet, with the number of matching products.</summary>
public sealed record FacetValue(string Value, int Count);

/// <summary>
/// A category-aware filter definition derived from the facts actually recorded for the products in
/// that category. It is never hard-coded per screen: browsing washing machines cannot offer a GPU
/// filter because the category has no such attribute.
/// </summary>
public sealed record FacetDefinition(
    string AttributeCode,
    string DisplayName,
    string Kind,
    string? Unit,
    decimal? Min,
    decimal? Max,
    IReadOnlyList<FacetValue> Values,
    IReadOnlyList<decimal>? NumericOptions = null);

/// <summary>
/// Derived filter metadata for a category, including available brands, price options, and attribute facets.
/// </summary>
public sealed record CategoryFilterMetadata(
    string CategoryCode,
    string CategoryName,
    IReadOnlyList<string> Brands,
    decimal? MinPrice,
    decimal? MaxPrice,
    IReadOnlyList<decimal> PriceOptions,
    IReadOnlyList<FacetDefinition> Facets);

/// <summary>Read side of the product catalogue. All values come from database facts.</summary>
public interface ICatalogService
{
    Task<IReadOnlyList<CategorySummary>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FacetDefinition>> GetFacetsAsync(string categoryCode, CancellationToken cancellationToken = default);

    Task<CategoryFilterMetadata> GetFilterMetadataAsync(string categoryCode, CancellationToken cancellationToken = default);

    Task<PagedResult<RankedProduct>> QueryAsync(ProductQuery query, CancellationToken cancellationToken = default);

    Task<ProductDetail?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductTruth?> GetTruthAsync(Guid productId, CancellationToken cancellationToken = default);
}
