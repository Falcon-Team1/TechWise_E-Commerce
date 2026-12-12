using System.Text.Json.Serialization;
using TechWise.Domain.Entities;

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
/// A constraint on a recorded fact, addressed by normalized attribute code or by the raw imported
/// fact name (for example <c>Connectivity</c>). It lets AI-assisted search filter on facts that were
/// never mapped to an attribute definition, without pretending the fact is a normalized attribute.
/// </summary>
public sealed record FactConstraint(
    string Field,
    string Operator,
    string? TextValue,
    decimal? NumericValue,
    decimal? MaxNumericValue);

/// <summary>
/// A preference that must not remove products, only influence relevance ranking. Weight is a
/// provider proposal clamped by the backend to a small, safe range.
/// </summary>
public sealed record FactPreference(
    string Field,
    string Operator,
    string? TextValue,
    decimal? NumericValue,
    decimal? MaxNumericValue,
    decimal Weight,
    string Reason);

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

    /// <summary>
    /// Exact brand selections from the browse filter. Multiple values are OR-ed, while a legacy
    /// single <see cref="Brand"/> remains a contains match for older callers.
    /// </summary>
    public IReadOnlyList<string> Brands { get; init; } = [];

    /// <summary>Free-text filter matched against name, brand and model (catalogue picker).</summary>
    public string? QueryText { get; init; }

    /// <summary>
    /// Set only by the zero-AI exact lookup. It pins execution to the one product whose name or
    /// manufacturer model number matched the request, so the answer cannot drift to a broader text
    /// match and no AI provider is consulted.
    /// </summary>
    public Guid? ExactProductId { get; init; }

    /// <summary>
    /// Optional ISO 4217 code. Products are never converted; this only limits the catalogue to
    /// products whose recorded price uses that currency.
    /// </summary>
    public string? CurrencyCode { get; init; }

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

    /// <summary>
    /// Category-agnostic constraints that can address raw recorded fact names. These execute as
    /// hard SQL filters and are intentionally hidden from the public interpretation response.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<FactConstraint> FactConstraints { get; init; } = [];

    /// <summary>Ranking-only preferences. They never remove a product. Hidden from the response.</summary>
    [JsonIgnore]
    public IReadOnlyList<FactPreference> SoftPreferences { get; init; } = [];

    /// <summary>Relevance terms used to rank matches. Hidden from the response.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> Keywords { get; init; } = [];

    public bool IsEmpty =>
        CategoryCode is null && Brand is null && Brands.Count == 0 && string.IsNullOrWhiteSpace(QueryText) && ExactProductId is null && CurrencyCode is null && MinPrice is null && MaxPrice is null
        && MinRamGb is null && MinStorageGb is null && MinGpuTier is null
        && MinResolutionWidth is null && MinRefreshHz is null && MinBatteryWh is null
        && MaxWeightKg is null && RequiresNoiseCancelling is null
        && AttributeConstraints.Count == 0
        && FactConstraints.Count == 0
        && SoftPreferences.Count == 0
        && Keywords.Count == 0;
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
    int ProductCount,
    CategoryCapabilities? Capabilities = null);

/// <summary>
/// Declared capabilities of a category. <c>false</c> means the question is not applicable to the
/// category, so the API must not substitute an "unknown" answer for a feature the category does not
/// support.
/// </summary>
public sealed record CategoryCapabilities(
    bool SupportsCompatibility,
    bool SupportsConditionGrading,
    bool SupportsSerialEvidence,
    bool SupportsExpiryOrShelfLife,
    bool SupportsEditionOrFormat,
    bool SupportsResale = true);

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
    IReadOnlyList<ProductImageSummary> Images,
    CategoryCapabilities? Capabilities = null);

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

public sealed record RankedProduct(ProductSummary Product, double MatchScore, IReadOnlyList<string> MatchReasons)
{
    /// <summary>
    /// Comparable recorded facts used by the discovery ranker. The product card keeps its short
    /// six-spec summary, while the ranker can still compare weight, graphics tier, battery and
    /// other evidence without issuing another query.
    /// </summary>
    public IReadOnlyList<SpecValue> EvidenceSpecs { get; init; } = [];
}

/// <summary>One evidence-backed material reason behind a discovery card.</summary>
public sealed record DiscoveryReason(string Label, string Detail, string? AttributeCode = null);

/// <summary>
/// A single recommendation in the one-submission discovery view. <see cref="Group"/> is either
/// <c>balanced</c> or <c>specialist</c>; <see cref="BestFor"/> is request-specific copy, and
/// <see cref="TradeOff"/> is present only when both sides of the comparison have recorded evidence.
/// </summary>
public sealed record DiscoveryCard(
    Guid ProductId,
    string Name,
    string Brand,
    string CategoryCode,
    decimal? Price,
    string CurrencyCode,
    string Group,
    string BestFor,
    string? TradeOff,
    double Score,
    IReadOnlyList<DiscoveryReason> Reasons,
    IReadOnlyList<ProductImageSummary> Images);

/// <summary>
/// The balanced-first / specialist-second presentation of the same eligible candidates. Both groups
/// use real catalogue products; no card is duplicated across groups.
/// </summary>
public sealed record DiscoveryGroup(
    string Key,
    string Title,
    string Explanation,
    IReadOnlyList<DiscoveryCard> Items);

/// <summary>
/// Request-specific discovery result. <see cref="Note"/> carries honest limitations such as an
/// unavailable currency comparison; it is not a conversational prompt.
/// </summary>
public sealed record DiscoveryResult(
    IReadOnlyList<DiscoveryGroup> Groups,
    IReadOnlyList<string> RequestedNeeds,
    string? Note);

/// <summary>One selectable value of a text or boolean facet, with the number of matching products.</summary>
public sealed record FacetValue(string Value, int Count);

/// <summary>
/// A category-aware filter definition derived from the facts actually recorded for the products in
/// that category. It is never hard-coded per screen: browsing washing machines cannot offer a GPU
/// filter because the category has no such attribute. The definition itself comes from
/// <see cref="AttributeDefinition"/>, so an empty category still exposes its declared schema.
/// </summary>
public sealed record FacetDefinition(
    string AttributeCode,
    string DisplayName,
    string Kind,
    string? Unit,
    decimal? Min,
    decimal? Max,
    IReadOnlyList<FacetValue> Values,
    IReadOnlyList<decimal>? NumericOptions = null,
    string FacetType = AttributeFacetTypeCodes.None,
    bool IsFilterable = true,
    string DataType = AttributeValueTypeCodes.Text,
    int DisplayOrder = 0);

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
    IReadOnlyList<FacetDefinition> Facets,
    string? CurrencyCode = null);

/// <summary>Read side of the product catalogue. All values come from database facts.</summary>
public interface ICatalogService
{
    Task<IReadOnlyList<CategorySummary>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FacetDefinition>> GetFacetsAsync(string categoryCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Typed facets for a category, optionally narrowed to the products that match the active
    /// filters. Each facet's own constraint is excluded from its counts so a user can see the
    /// alternatives that selecting it would allow.
    /// </summary>
    Task<IReadOnlyList<FacetDefinition>> GetFacetsAsync(
        string categoryCode,
        StructuredRequirements? filters,
        CancellationToken cancellationToken = default);

    Task<CategoryFilterMetadata> GetFilterMetadataAsync(string categoryCode, CancellationToken cancellationToken = default);

    Task<CategoryFilterMetadata> GetFilterMetadataAsync(
        string categoryCode,
        StructuredRequirements? filters,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates submitted filter fields against the category's declared attribute schema. Unknown
    /// fields, non-filterable fields, wrong value types, and values outside a declared enum are
    /// rejected before any query runs.
    /// </summary>
    Task<TechWise.Application.Validation.ValidationResult> ValidateFiltersAsync(
        StructuredRequirements requirements,
        CancellationToken cancellationToken = default);

    Task<PagedResult<RankedProduct>> QueryAsync(ProductQuery query, CancellationToken cancellationToken = default);

    Task<ProductDetail?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<ProductTruth?> GetTruthAsync(Guid productId, CancellationToken cancellationToken = default);
}
