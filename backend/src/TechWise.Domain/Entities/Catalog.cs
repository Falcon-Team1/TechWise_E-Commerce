namespace TechWise.Domain.Entities;

/// <summary>
/// RL-09 Category — product taxonomy. Self-referencing hierarchy (supports sub-categories).
/// </summary>
public class Category
{
    public Guid CategoryId { get; set; } = Guid.CreateVersion7();
    public string CategoryCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? ParentCategoryId { get; set; }
    public int DisplayOrder { get; set; }

    /// <summary>
    /// Category capabilities are declared, not inferred. A capability that is false means the
    /// corresponding product intelligence must not claim an answer for that category; it does not
    /// mean the opposite answer is true. For example, a category without
    /// <see cref="SupportsCompatibility"/> reports "not applicable" rather than "unknown".
    /// </summary>
    public bool SupportsCompatibility { get; set; } = true;
    public bool SupportsConditionGrading { get; set; } = true;
    public bool SupportsSerialEvidence { get; set; } = true;
    public bool SupportsExpiryOrShelfLife { get; set; }
    public bool SupportsEditionOrFormat { get; set; }

    /// <summary>
    /// Whether products in this category may enter the second-life marketplace at all. Declared per
    /// category; a category that cannot be safely resold refuses listing creation and eligibility.
    /// </summary>
    public bool SupportsResale { get; set; } = true;

    public Category? ParentCategory { get; set; }
    public ICollection<Category> Children { get; set; } = [];
    public ICollection<Product> Products { get; set; } = [];
    public ICollection<AttributeDefinition> AttributeDefinitions { get; set; } = [];
}

/// <summary>RL-07 Product — a model/SKU. Carries no ownership or physical history (LP-02).</summary>
public class Product
{
    public Guid ProductId { get; set; } = Guid.CreateVersion7();
    public string Name { get; set; } = string.Empty;
    public string BrandReference { get; set; } = string.Empty;
    public string ModelNumber { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public string? Description { get; set; }
    public string StatusCode { get; set; } = ProductStatusCodeCodes.Published;

    /// <summary>Reference asking price for discovery surfaces. Not a purchase record.</summary>
    public decimal? ReferencePrice { get; set; }
    public string CurrencyCode { get; set; } = "EGP";

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public byte[]? RowVersion { get; set; }

    public Category? Category { get; set; }
    public ICollection<ProductFact> Facts { get; set; } = [];
    public ICollection<ProductAsset> Assets { get; set; } = [];
    public ICollection<Review> Reviews { get; set; } = [];
    public ICollection<CompatibilityRelationship> OutgoingCompatibility { get; set; } = [];
    public ICollection<CompatibilityRelationship> IncomingCompatibility { get; set; } = [];
    public ICollection<ProductImage> Images { get; set; } = [];
    public ICollection<ProductOffer> Offers { get; set; } = [];
}

/// <summary>
/// A supplier that publishes an offer for a product. Supplier identity is separate from product
/// identity, so one product can carry several genuine observations without duplicating the model.
/// </summary>
public class Supplier
{
    public Guid SupplierId { get; set; } = Guid.CreateVersion7();
    public string SupplierCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// True only when TechWise itself can take an internal order. Retailer observations stay false:
    /// their action is an external visit, never a TechWise checkout.
    /// </summary>
    public bool IsInternal { get; set; }
    public string? HomepageUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<ProductOffer> Offers { get; set; } = [];
}

/// <summary>
/// An observed price for one exact product variant from one supplier. The native price, currency,
/// condition, availability, source page, and observation time are kept as observed. No conversion
/// and no invented offer is performed here.
/// </summary>
public class ProductOffer
{
    public Guid ProductOfferId { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }
    public Guid SupplierId { get; set; }

    /// <summary>The supplier's own stable offer identifier, unique per supplier.</summary>
    public string SupplierOfferId { get; set; } = string.Empty;

    /// <summary>
    /// The exact variant the offer belongs to. Two offers are only comparable when this value,
    /// the condition, and the currency all match.
    /// </summary>
    public string VariantKey { get; set; } = string.Empty;
    public string ConditionCode { get; set; } = OfferConditionCodes.New;
    public decimal NativePrice { get; set; }
    public string CurrencyCode { get; set; } = "GBP";

    /// <summary>
    /// <see cref="OfferAvailabilityCodes.Available"/>, <see cref="OfferAvailabilityCodes.Unavailable"/>,
    /// or <see cref="OfferAvailabilityCodes.Unknown"/> when the source did not state stock.
    /// </summary>
    public string AvailabilityCode { get; set; } = OfferAvailabilityCodes.Unknown;
    public decimal? ShippingAmount { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public DateTimeOffset ObservedAt { get; set; }
    public bool IsPurchasableInternally { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Product? Product { get; set; }
    public Supplier? Supplier { get; set; }
}

/// <summary>
/// RL-07a ProductImage — catalogue-owned image metadata. The URL points to a locally hosted asset
/// and the provenance fields make clear when the photograph is illustrative rather than a verified
/// photograph of the exact model.
/// </summary>
public class ProductImage
{
    public Guid ProductImageId { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string AltText { get; set; } = string.Empty;
    public string? Caption { get; set; }
    public string? SourceReference { get; set; }
    public string? LicenseCode { get; set; }
    public bool IsIllustrative { get; set; }
    public int DisplayOrder { get; set; }

    public Product? Product { get; set; }
}

/// <summary>
/// RL-10 AttributeDefinition — category-scoped specification definition. Attribute codes are the
/// stable keys used by deterministic filtering (for example <c>ram_gb</c>).
/// </summary>
public class AttributeDefinition
{
    public Guid AttributeDefinitionId { get; set; } = Guid.CreateVersion7();
    public Guid PrimaryCategoryId { get; set; }
    public string AttributeCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Logical value type: <c>text</c>, <c>number</c>, <c>boolean</c>, <c>enum</c>.</summary>
    public string ValueTypeCode { get; set; } = "text";
    public string? UnitCode { get; set; }

    /// <summary>
    /// How the value should be presented as a browse filter. It is a presentation hint only; the
    /// matching itself is always derived from <see cref="ValueTypeCode"/> and the recorded facts.
    /// </summary>
    public string FacetTypeCode { get; set; } = AttributeFacetTypeCodes.None;

    /// <summary>
    /// True when a product in this category is expected to record the attribute. It is a data-quality
    /// signal; absence of a required fact is never filled with a guessed value.
    /// </summary>
    public bool IsRequired { get; set; }

    public bool IsFilterable { get; set; }
    public bool IsComparable { get; set; }
    public int DisplayOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Category? PrimaryCategory { get; set; }
    public ICollection<AttributeAllowedValue> AllowedValues { get; set; } = [];
}

/// <summary>RL-44 AttributeAllowedValue — permitted values for an enum attribute.</summary>
public class AttributeAllowedValue
{
    public Guid AttributeDefinitionId { get; set; }
    public string AllowedValueCode { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }

    public AttributeDefinition? AttributeDefinition { get; set; }
}
