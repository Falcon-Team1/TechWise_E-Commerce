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
    public bool IsFilterable { get; set; }
    public bool IsComparable { get; set; }
    public int DisplayOrder { get; set; }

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
