using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Entities;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Persistence root for the TechWise relational model.
/// <para>
/// Physical mapping decisions (recorded in <c>docs/DATABASE_IMPLEMENTATION.md</c>):
/// opaque <c>Guid</c> primary keys, <c>DateTimeOffset</c> timestamps, <c>decimal(18,2)</c> money,
/// <c>decimal(9,4)</c> scores, controlled-vocabulary codes as short strings, and <c>rowversion</c>
/// concurrency on mutable aggregates. The logical design is DBMS-neutral; this is its SQL Server
/// projection and it does not change any relation, key, or cardinality.
/// </para>
/// </summary>
public sealed class TechWiseDbContext(DbContextOptions<TechWiseDbContext> options) : DbContext(options)
{
    // Domain 1 — access and identity
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRoleAssignment> UserRoleAssignments => Set<UserRoleAssignment>();
    public DbSet<RolePermissionAssignment> RolePermissionAssignments => Set<RolePermissionAssignment>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    // Domain 2 — product catalogue
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<AttributeDefinition> AttributeDefinitions => Set<AttributeDefinition>();
    public DbSet<AttributeAllowedValue> AttributeAllowedValues => Set<AttributeAllowedValue>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<ProductOffer> ProductOffers => Set<ProductOffer>();

    // Domain 3 — product truth and provenance
    public DbSet<ProductSource> ProductSources => Set<ProductSource>();
    public DbSet<ProductFact> ProductFacts => Set<ProductFact>();
    public DbSet<InformationConflict> InformationConflicts => Set<InformationConflict>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<FactEvidenceLink> FactEvidenceLinks => Set<FactEvidenceLink>();

    // Domain 4 — product asset and ownership
    public DbSet<ProductAsset> ProductAssets => Set<ProductAsset>();
    public DbSet<ProductAssetIdentifier> ProductAssetIdentifiers => Set<ProductAssetIdentifier>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<OwnershipPeriod> OwnershipPeriods => Set<OwnershipPeriod>();
    public DbSet<OwnershipTransfer> OwnershipTransfers => Set<OwnershipTransfer>();
    public DbSet<OwnershipValidation> OwnershipValidations => Set<OwnershipValidation>();
    public DbSet<UsageRecord> UsageRecords => Set<UsageRecord>();
    public DbSet<ValidationEvidenceLink> ValidationEvidenceLinks => Set<ValidationEvidenceLink>();

    // Domain 5 — evidence and condition
    public DbSet<EvidenceRequirement> EvidenceRequirements => Set<EvidenceRequirement>();
    public DbSet<EvidenceSubmission> EvidenceSubmissions => Set<EvidenceSubmission>();
    public DbSet<EvidenceItem> EvidenceItems => Set<EvidenceItem>();
    public DbSet<EvidenceBlob> EvidenceBlobs => Set<EvidenceBlob>();
    public DbSet<EvidenceAssessment> EvidenceAssessments => Set<EvidenceAssessment>();
    public DbSet<ConditionClaim> ConditionClaims => Set<ConditionClaim>();
    public DbSet<ConditionAssessment> ConditionAssessments => Set<ConditionAssessment>();
    public DbSet<SubmissionRequirementLink> SubmissionRequirementLinks => Set<SubmissionRequirementLink>();

    // Domain 6 — second-life marketplace
    public DbSet<ResaleListing> ResaleListings => Set<ResaleListing>();
    public DbSet<ListingPhoto> ListingPhotos => Set<ListingPhoto>();
    public DbSet<ListingStatusEvent> ListingStatusEvents => Set<ListingStatusEvent>();
    public DbSet<ListingEligibilityAssessment> ListingEligibilityAssessments => Set<ListingEligibilityAssessment>();
    public DbSet<BlockingCondition> BlockingConditions => Set<BlockingCondition>();
    public DbSet<PriceRecord> PriceRecords => Set<PriceRecord>();
    public DbSet<EligibilityEvidenceBasis> EligibilityEvidenceBases => Set<EligibilityEvidenceBasis>();
    public DbSet<EligibilityOwnershipBasis> EligibilityOwnershipBases => Set<EligibilityOwnershipBasis>();
    public DbSet<EligibilityConditionBasis> EligibilityConditionBases => Set<EligibilityConditionBasis>();

    // Domain 7 — compatibility
    public DbSet<CompatibilityRule> CompatibilityRules => Set<CompatibilityRule>();
    public DbSet<CompatibilityRelationship> CompatibilityRelationships => Set<CompatibilityRelationship>();
    public DbSet<CompatibilityCondition> CompatibilityConditions => Set<CompatibilityCondition>();

    // Domain 8 — decision support
    public DbSet<DecisionCriterion> DecisionCriteria => Set<DecisionCriterion>();
    public DbSet<CriterionWeight> CriterionWeights => Set<CriterionWeight>();
    public DbSet<ScoringRule> ScoringRules => Set<ScoringRule>();
    public DbSet<RuleVersion> RuleVersions => Set<RuleVersion>();
    public DbSet<DecisionRequest> DecisionRequests => Set<DecisionRequest>();
    public DbSet<DecisionResult> DecisionResults => Set<DecisionResult>();
    public DbSet<DecisionResultItem> DecisionResultItems => Set<DecisionResultItem>();
    public DbSet<DecisionExplanation> DecisionExplanations => Set<DecisionExplanation>();
    public DbSet<SavedComparison> SavedComparisons => Set<SavedComparison>();
    public DbSet<SavedComparisonItem> SavedComparisonItems => Set<SavedComparisonItem>();
    public DbSet<DecisionRequestCandidateProduct> DecisionRequestCandidateProducts => Set<DecisionRequestCandidateProduct>();
    public DbSet<DecisionRequestCandidateAsset> DecisionRequestCandidateAssets => Set<DecisionRequestCandidateAsset>();

    // Domain 9 — audit
    public DbSet<AuditRecord> AuditRecords => Set<AuditRecord>();

    // Commerce
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema("dbo");
        ConfigureIdentity(modelBuilder);
        ConfigureCatalog(modelBuilder);
        ConfigureProductTruth(modelBuilder);
        ConfigureAssets(modelBuilder);
        ConfigureEvidence(modelBuilder);
        ConfigureCompatibility(modelBuilder);
        ConfigureMarketplace(modelBuilder);
        ConfigureDecisionSupport(modelBuilder);
        ConfigureAudit(modelBuilder);
        ConfigureCommerce(modelBuilder);
    }

    // Tables are pluralised per DbSet; every column uses the logical attribute names.
    private static string Table(string name) => name;

    private static void ConfigureIdentity(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.ToTable(Table("Users"));
            e.HasKey(x => x.UserId);
            e.Property(x => x.ContactEmail).HasMaxLength(320).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(512);
            e.Property(x => x.AccountStatusCode).HasMaxLength(32).IsRequired();
            e.HasIndex(x => x.ContactEmail).IsUnique().HasDatabaseName("AK_User_ContactEmail");
            e.HasIndex(x => x.AccountStatusCode);
        });

        b.Entity<Role>(e =>
        {
            e.ToTable(Table("Roles"));
            e.HasKey(x => x.RoleId);
            e.Property(x => x.RoleCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => x.RoleCode).IsUnique().HasDatabaseName("AK_Role_RoleCode");
        });

        b.Entity<Permission>(e =>
        {
            e.ToTable(Table("Permissions"));
            e.HasKey(x => x.PermissionId);
            e.Property(x => x.PermissionCode).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.HasIndex(x => x.PermissionCode).IsUnique().HasDatabaseName("AK_Permission_PermissionCode");
        });

        b.Entity<UserRoleAssignment>(e =>
        {
            e.ToTable(Table("UserRoleAssignments"));
            e.HasKey(x => x.UserRoleAssignmentId);
            e.HasOne(x => x.User).WithMany(x => x.RoleAssignments)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Role).WithMany(x => x.UserAssignments)
                .HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            // At most one open assignment per user/role pair (AK-USER-01, open rows only).
            e.HasIndex(x => new { x.UserId, x.RoleId })
                .IsUnique()
                .HasFilter("[EndedAt] IS NULL")
                .HasDatabaseName("AK_UserRoleAssignment_Open");
        });

        b.Entity<RolePermissionAssignment>(e =>
        {
            e.ToTable(Table("RolePermissionAssignments"));
            e.HasKey(x => x.RolePermissionAssignmentId);
            e.HasOne(x => x.Role).WithMany(x => x.PermissionAssignments)
                .HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Permission).WithMany(x => x.RoleAssignments)
                .HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.RoleId, x.PermissionId })
                .IsUnique()
                .HasFilter("[EndedAt] IS NULL")
                .HasDatabaseName("AK_RolePermissionAssignment_Open");
        });

        b.Entity<UserPreference>(e =>
        {
            e.ToTable(Table("UserPreferences"));
            e.HasKey(x => x.UserPreferenceId);
            e.Property(x => x.PreferenceType).HasMaxLength(64).IsRequired();
            e.Property(x => x.PreferenceScope).HasMaxLength(120).IsRequired();
            e.Property(x => x.PreferenceValue).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.User).WithMany(x => x.Preferences)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.PreferenceType, x.PreferenceScope })
                .IsUnique()
                .HasDatabaseName("AK_UserPreference_Scope");
        });

        b.Entity<RefreshToken>(e =>
        {
            e.ToTable(Table("RefreshTokens"));
            e.HasKey(x => x.RefreshTokenId);
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.HasOne(x => x.User).WithMany(x => x.RefreshTokens)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("AK_RefreshToken_TokenHash");
            e.HasIndex(x => new { x.UserId, x.ExpiresAtUtc });
        });

        b.Entity<PasswordResetToken>(e =>
        {
            e.ToTable(Table("PasswordResetTokens"));
            e.HasKey(x => x.PasswordResetTokenId);
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.HasOne(x => x.User).WithMany(x => x.PasswordResetTokens)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("AK_PasswordResetToken_TokenHash");
            e.HasIndex(x => new { x.UserId, x.ExpiresAtUtc });
        });
    }

    private static void ConfigureCatalog(ModelBuilder b)
    {
        b.Entity<Category>(e =>
        {
            e.ToTable(Table("Categories"));
            e.HasKey(x => x.CategoryId);
            e.Property(x => x.CategoryCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.CategoryCode).IsUnique().HasDatabaseName("AK_Category_CategoryCode");
            // Capability flags are declared per category; false means "not applicable", not "no".
            e.Property(x => x.SupportsCompatibility).HasDefaultValue(true);
            e.Property(x => x.SupportsConditionGrading).HasDefaultValue(true);
            e.Property(x => x.SupportsSerialEvidence).HasDefaultValue(true);
            e.Property(x => x.SupportsResale).HasDefaultValue(true);
            e.HasOne(x => x.ParentCategory).WithMany(x => x.Children)
                .HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Product>(e =>
        {
            e.ToTable(Table("Products"));
            e.HasKey(x => x.ProductId);
            e.Property(x => x.Name).HasMaxLength(300).IsRequired();
            e.Property(x => x.BrandReference).HasMaxLength(120).IsRequired();
            e.Property(x => x.ModelNumber).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.StatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.ReferencePrice).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Category).WithMany(x => x.Products)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            // IX-08: brand/model identification (conditional candidate key pending D-01).
            e.HasIndex(x => new { x.BrandReference, x.ModelNumber })
                .HasDatabaseName("IX_Product_Brand_Model");
            e.HasIndex(x => new { x.CategoryId, x.StatusCode });
        });

        b.Entity<ProductImage>(e =>
        {
            e.ToTable(Table("ProductImages"));
            e.HasKey(x => x.ProductImageId);
            e.Property(x => x.ImageUrl).HasMaxLength(500).IsRequired();
            e.Property(x => x.AltText).HasMaxLength(300).IsRequired();
            e.Property(x => x.Caption).HasMaxLength(500);
            e.Property(x => x.SourceReference).HasMaxLength(300);
            e.Property(x => x.LicenseCode).HasMaxLength(64);
            e.HasOne(x => x.Product).WithMany(x => x.Images)
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ProductId, x.DisplayOrder })
                .HasDatabaseName("IX_ProductImage_Product_Order");
        });

        b.Entity<AttributeDefinition>(e =>
        {
            e.ToTable(Table("AttributeDefinitions"));
            e.HasKey(x => x.AttributeDefinitionId);
            e.Property(x => x.AttributeCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(x => x.ValueTypeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.UnitCode).HasMaxLength(32);
            e.Property(x => x.FacetTypeCode).HasMaxLength(32).IsRequired()
                .HasDefaultValue(AttributeFacetTypeCodes.None);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            e.Property(x => x.UpdatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            e.HasOne(x => x.PrimaryCategory).WithMany(x => x.AttributeDefinitions)
                .HasForeignKey(x => x.PrimaryCategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.PrimaryCategoryId, x.AttributeCode }).IsUnique()
                .HasDatabaseName("AK_AttributeDefinition_Category_Code");
            e.HasIndex(x => new { x.PrimaryCategoryId, x.IsFilterable })
                .HasDatabaseName("IX_AttributeDefinition_Category_Filterable");
        });

        b.Entity<AttributeAllowedValue>(e =>
        {
            e.ToTable(Table("AttributeAllowedValues"));
            e.HasKey(x => new { x.AttributeDefinitionId, x.AllowedValueCode });
            e.Property(x => x.AllowedValueCode).HasMaxLength(64);
            e.HasOne(x => x.AttributeDefinition).WithMany(x => x.AllowedValues)
                .HasForeignKey(x => x.AttributeDefinitionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Supplier>(e =>
        {
            e.ToTable(Table("Suppliers"));
            e.HasKey(x => x.SupplierId);
            e.Property(x => x.SupplierCode).HasMaxLength(80).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(x => x.HomepageUrl).HasMaxLength(1000);
            e.HasIndex(x => x.SupplierCode).IsUnique().HasDatabaseName("AK_Supplier_SupplierCode");
        });

        b.Entity<ProductOffer>(e =>
        {
            e.ToTable(Table("ProductOffers"));
            e.HasKey(x => x.ProductOfferId);
            e.Property(x => x.SupplierOfferId).HasMaxLength(300).IsRequired();
            e.Property(x => x.VariantKey).HasMaxLength(200).IsRequired();
            e.Property(x => x.ConditionCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.NativePrice).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            e.Property(x => x.AvailabilityCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.ShippingAmount).HasPrecision(18, 2);
            e.Property(x => x.SourceUrl).HasMaxLength(1000).IsRequired();
            e.HasOne(x => x.Product).WithMany(x => x.Offers)
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Supplier).WithMany(x => x.Offers)
                .HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            // One supplier cannot import the same offer twice.
            e.HasIndex(x => new { x.SupplierId, x.SupplierOfferId }).IsUnique()
                .HasDatabaseName("AK_ProductOffer_Supplier_Offer");
            // The best-deal query filters exactly on these columns.
            e.HasIndex(x => new { x.ProductId, x.VariantKey, x.ConditionCode, x.CurrencyCode, x.AvailabilityCode })
                .HasDatabaseName("IX_ProductOffer_Comparable");
        });
    }

    private static void ConfigureProductTruth(ModelBuilder b)
    {
        b.Entity<ProductSource>(e =>
        {
            e.ToTable(Table("ProductSources"));
            e.HasKey(x => x.ProductSourceId);
            e.Property(x => x.SourceTypeCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.SourceReference).HasMaxLength(500).IsRequired();
            e.Property(x => x.PublisherName).HasMaxLength(200);
            e.Property(x => x.Url).HasMaxLength(1000);
            e.HasIndex(x => new { x.SourceTypeCode, x.SourceReference, x.RetrievedAt })
                .HasDatabaseName("AK_ProductSource_Reference");
        });

        b.Entity<ProductFact>(e =>
        {
            e.ToTable(Table("ProductFacts"));
            e.HasKey(x => x.ProductFactId);
            e.Property(x => x.FactName).HasMaxLength(200).IsRequired();
            e.Property(x => x.TextValue).HasMaxLength(4000);
            e.Property(x => x.NumericValue).HasPrecision(18, 4);
            e.Property(x => x.NormalizedValue).HasMaxLength(AttributeValueNormalizer.MaxLength);
            e.Property(x => x.UnitCode).HasMaxLength(32);
            e.Property(x => x.ProducerTypeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.ConfidenceLevelCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.VerificationStatusCode).HasMaxLength(32).IsRequired();
            e.HasOne(x => x.Product).WithMany(x => x.Facts)
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AttributeDefinition).WithMany()
                .HasForeignKey(x => x.AttributeDefinitionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PrimarySource).WithMany()
                .HasForeignKey(x => x.PrimarySourceId).OnDelete(DeleteBehavior.Restrict);
            // IX-14 provenance review; IX-09 product/attribute lookup for deterministic filtering.
            e.HasIndex(x => x.PrimarySourceId);
            e.HasIndex(x => new { x.ProductId, x.AttributeDefinitionId })
                .HasDatabaseName("IX_ProductFact_Product_Attribute");
            e.HasIndex(x => new { x.AttributeDefinitionId, x.NumericValue })
                .HasDatabaseName("IX_ProductFact_Attribute_Numeric");
            e.HasIndex(x => new { x.AttributeDefinitionId, x.NormalizedValue })
                .HasDatabaseName("IX_ProductFact_Attribute_Normalized");
        });

        b.Entity<InformationConflict>(e =>
        {
            e.ToTable(Table("InformationConflicts"));
            e.HasKey(x => x.InformationConflictId);
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.Property(x => x.ResolutionStatusCode).HasMaxLength(32);
            e.HasOne(x => x.ProductFactA).WithMany(x => x.ConflictsAsFactA)
                .HasForeignKey(x => x.ProductFactAId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ProductFactB).WithMany(x => x.ConflictsAsFactB)
                .HasForeignKey(x => x.ProductFactBId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Review>(e =>
        {
            e.ToTable(Table("Reviews"));
            e.HasKey(x => x.ReviewId);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Body).HasMaxLength(8000).IsRequired();
            e.HasOne(x => x.Product).WithMany(x => x.Reviews)
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ProductAsset).WithMany(x => x.Reviews)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Author).WithMany()
                .HasForeignKey(x => x.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
            // One verified review per asset per author.
            e.HasIndex(x => new { x.ProductAssetId, x.AuthorUserId })
                .IsUnique()
                .HasFilter("[ProductAssetId] IS NOT NULL")
                .HasDatabaseName("AK_Review_Asset_Author");
            e.HasIndex(x => new { x.ProductId, x.CreatedAt });
            e.ToTable(t => t.HasCheckConstraint("CK_Review_Rating", "[Rating] BETWEEN 1 AND 5"));
        });

        b.Entity<FactEvidenceLink>(e =>
        {
            e.ToTable(Table("FactEvidenceLinks"));
            e.HasKey(x => new { x.ProductFactId, x.EvidenceSubmissionId });
            e.HasOne(x => x.ProductFact).WithMany(x => x.EvidenceLinks)
                .HasForeignKey(x => x.ProductFactId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.EvidenceSubmission).WithMany(x => x.FactLinks)
                .HasForeignKey(x => x.EvidenceSubmissionId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureAssets(ModelBuilder b)
    {
        b.Entity<ProductAsset>(e =>
        {
            e.ToTable(Table("ProductAssets"));
            e.HasKey(x => x.ProductAssetId);
            e.Property(x => x.StatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.ConditionGradeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Product).WithMany(x => x.Assets)
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductId, x.StatusCode });
        });

        b.Entity<ProductAssetIdentifier>(e =>
        {
            e.ToTable(Table("ProductAssetIdentifiers"));
            e.HasKey(x => x.ProductAssetIdentifierId);
            e.Property(x => x.IdentifierTypeCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.IdentifierValue).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.ProductAsset).WithMany(x => x.Identifiers)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ProductAssetId, x.IdentifierTypeCode, x.IdentifierValue })
                .IsUnique()
                .HasDatabaseName("AK_ProductAssetIdentifier_Value");
        });

        b.Entity<Purchase>(e =>
        {
            e.ToTable(Table("Purchases"));
            e.HasKey(x => x.PurchaseId);
            e.Property(x => x.AcquisitionChannelCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.ExternalOrderReference).HasMaxLength(200);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            e.HasOne(x => x.ProductAsset).WithMany()
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Purchaser).WithMany()
                .HasForeignKey(x => x.PurchaserUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AcquisitionChannelCode, x.ExternalOrderReference })
                .HasDatabaseName("IX_Purchase_Channel_Reference");
            e.HasIndex(x => new { x.PurchaserUserId, x.PurchasedAt });
        });

        b.Entity<OwnershipPeriod>(e =>
        {
            e.ToTable(Table("OwnershipPeriods"));
            e.HasKey(x => x.OwnershipPeriodId);
            e.Property(x => x.StatusCode).HasMaxLength(32).IsRequired();
            e.HasOne(x => x.ProductAsset).WithMany(x => x.OwnershipPeriods)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OriginatingPurchase).WithMany(x => x.OwnershipPeriods)
                .HasForeignKey(x => x.OriginatingPurchaseId).OnDelete(DeleteBehavior.Restrict);

            // A transfer opens at most one period (inverse 1:1).
            e.HasIndex(x => x.OpeningTransferId).IsUnique()
                .HasFilter("[OpeningTransferId] IS NOT NULL")
                .HasDatabaseName("AK_OwnershipPeriod_OpeningTransfer");

            // AK: an asset cannot have two periods starting at the same instant.
            e.HasIndex(x => new { x.ProductAssetId, x.PeriodStartAt }).IsUnique()
                .HasDatabaseName("AK_OwnershipPeriod_Asset_Start");

            // At most one open (Active) period per asset: current ownership is derived from it.
            e.HasIndex(x => x.ProductAssetId).IsUnique()
                .HasFilter("[PeriodEndAt] IS NULL AND [StatusCode] = 'Active'")
                .HasDatabaseName("UQ_OwnershipPeriod_ActivePerAsset");

            e.HasIndex(x => new { x.UserId, x.StatusCode });
        });

        b.Entity<OwnershipTransfer>(e =>
        {
            e.ToTable(Table("OwnershipTransfers"));
            e.HasKey(x => x.OwnershipTransferId);
            e.Property(x => x.StatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasOne(x => x.ProductAsset).WithMany()
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PriorOwnershipPeriod).WithMany()
                .HasForeignKey(x => x.PriorOwnershipPeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NewOwner).WithMany()
                .HasForeignKey(x => x.NewOwnerUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OpenedPeriod).WithOne(x => x.OpeningTransfer)
                .HasForeignKey<OwnershipPeriod>(x => x.OpeningTransferId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductAssetId, x.TransferredAt });
            e.HasIndex(x => x.ResaleListingId);
        });

        b.Entity<OwnershipValidation>(e =>
        {
            e.ToTable(Table("OwnershipValidations"));
            e.HasKey(x => x.OwnershipValidationId);
            e.Property(x => x.OutcomeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Detail).HasMaxLength(2000);
            e.HasOne(x => x.ProductAsset).WithMany(x => x.Validations)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OwnershipPeriod).WithMany(x => x.Validations)
                .HasForeignKey(x => x.OwnershipPeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ValidatedBy).WithMany()
                .HasForeignKey(x => x.ValidatedByUserId).OnDelete(DeleteBehavior.Restrict);
            // IX-21: validation history per asset.
            e.HasIndex(x => new { x.ProductAssetId, x.ValidatedAt });
        });

        b.Entity<UsageRecord>(e =>
        {
            e.ToTable(Table("UsageRecords"));
            e.HasKey(x => x.UsageRecordId);
            e.Property(x => x.UsageMetricCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.Value).HasPrecision(18, 4);
            e.Property(x => x.UnitCode).HasMaxLength(32);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasOne(x => x.ProductAsset).WithMany(x => x.UsageRecords)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.RecordedBy).WithMany()
                .HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductAssetId, x.RecordedAt });
        });

        b.Entity<ValidationEvidenceLink>(e =>
        {
            e.ToTable(Table("ValidationEvidenceLinks"));
            e.HasKey(x => new { x.OwnershipValidationId, x.EvidenceSubmissionId });
            e.HasOne(x => x.OwnershipValidation).WithMany(x => x.EvidenceLinks)
                .HasForeignKey(x => x.OwnershipValidationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.EvidenceSubmission).WithMany(x => x.ValidationLinks)
                .HasForeignKey(x => x.EvidenceSubmissionId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureEvidence(ModelBuilder b)
    {
        b.Entity<EvidenceRequirement>(e =>
        {
            e.ToTable(Table("EvidenceRequirements"));
            e.HasKey(x => x.EvidenceRequirementId);
            e.Property(x => x.PurposeCode).HasMaxLength(48).IsRequired();
            e.Property(x => x.EvidenceTypeCode).HasMaxLength(48).IsRequired();
            e.Property(x => x.PolicyReference).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.HasOne(x => x.PrimaryCategory).WithMany()
                .HasForeignKey(x => x.PrimaryCategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.PrimaryCategoryId, x.PurposeCode, x.EvidenceTypeCode, x.PolicyReference })
                .HasDatabaseName("AK_EvidenceRequirement_Key");
        });

        b.Entity<EvidenceSubmission>(e =>
        {
            e.ToTable(Table("EvidenceSubmissions"));
            e.HasKey(x => x.EvidenceSubmissionId);
            e.Property(x => x.PurposeCode).HasMaxLength(48).IsRequired();
            e.Property(x => x.ReviewStatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Note).HasMaxLength(2000);
            e.HasOne(x => x.ProductAsset).WithMany()
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ResaleListing).WithMany(x => x.EvidenceSubmissions)
                .HasForeignKey(x => x.ResaleListingId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SubmittedBy).WithMany()
                .HasForeignKey(x => x.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
            // IX-22 / IX-23: submission queues per asset and per listing.
            e.HasIndex(x => new { x.ProductAssetId, x.SubmittedAt });
            e.HasIndex(x => new { x.ResaleListingId, x.SubmittedAt });
        });

        b.Entity<EvidenceItem>(e =>
        {
            e.ToTable(Table("EvidenceItems"));
            e.HasKey(x => x.EvidenceItemId);
            e.Property(x => x.EvidenceTypeCode).HasMaxLength(48).IsRequired();
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(120);
            e.Property(x => x.StorageReference).HasMaxLength(500).IsRequired();
            e.Property(x => x.Sha256).HasMaxLength(64);
            e.HasOne(x => x.EvidenceSubmission).WithMany(x => x.Items)
                .HasForeignKey(x => x.EvidenceSubmissionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.EvidenceSubmissionId);
        });

        b.Entity<EvidenceBlob>(e =>
        {
            e.ToTable(Table("EvidenceBlobs"));
            e.HasKey(x => x.EvidenceBlobId);
            e.Property(x => x.StorageReference).HasMaxLength(300).IsRequired();
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            e.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            e.Property(x => x.Content).HasColumnType("varbinary(max)").IsRequired();
            e.HasIndex(x => x.StorageReference).IsUnique()
                .HasDatabaseName("AK_EvidenceBlob_StorageReference");
        });

        b.Entity<EvidenceAssessment>(e =>
        {
            e.ToTable(Table("EvidenceAssessments"));
            e.HasKey(x => x.EvidenceAssessmentId);
            e.Property(x => x.OutcomeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.ConfidenceLevelCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Detail).HasMaxLength(2000);
            e.HasOne(x => x.EvidenceSubmission).WithMany(x => x.Assessments)
                .HasForeignKey(x => x.EvidenceSubmissionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AssessedBy).WithMany()
                .HasForeignKey(x => x.AssessedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.EvidenceSubmissionId, x.AssessedAt });
        });

        b.Entity<ConditionClaim>(e =>
        {
            e.ToTable(Table("ConditionClaims"));
            e.HasKey(x => x.ConditionClaimId);
            e.Property(x => x.ClaimedGradeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Statement).HasMaxLength(2000);
            e.HasOne(x => x.ProductAsset).WithMany(x => x.ConditionClaims)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ClaimedBy).WithMany()
                .HasForeignKey(x => x.ClaimedByUserId).OnDelete(DeleteBehavior.Restrict);
            // IX-25: claim history per asset.
            e.HasIndex(x => new { x.ProductAssetId, x.ClaimedAt });
        });

        b.Entity<ConditionAssessment>(e =>
        {
            e.ToTable(Table("ConditionAssessments"));
            e.HasKey(x => x.ConditionAssessmentId);
            e.Property(x => x.GradeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Detail).HasMaxLength(2000);
            e.HasOne(x => x.ProductAsset).WithMany(x => x.ConditionAssessments)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AssessedBy).WithMany()
                .HasForeignKey(x => x.AssessedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductAssetId, x.AssessedAt });
        });

        b.Entity<SubmissionRequirementLink>(e =>
        {
            e.ToTable(Table("SubmissionRequirementLinks"));
            e.HasKey(x => new { x.EvidenceSubmissionId, x.EvidenceRequirementId });
            e.HasOne(x => x.EvidenceSubmission).WithMany(x => x.RequirementLinks)
                .HasForeignKey(x => x.EvidenceSubmissionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.EvidenceRequirement).WithMany(x => x.SubmissionLinks)
                .HasForeignKey(x => x.EvidenceRequirementId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureCompatibility(ModelBuilder b)
    {
        b.Entity<CompatibilityRule>(e =>
        {
            e.ToTable(Table("CompatibilityRules"));
            e.HasKey(x => x.CompatibilityRuleId);
            e.Property(x => x.RuleCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.VersionLabel).HasMaxLength(32).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.HasIndex(x => new { x.RuleCode, x.VersionLabel }).IsUnique()
                .HasDatabaseName("AK_CompatibilityRule_Code_Version");
        });

        b.Entity<CompatibilityRelationship>(e =>
        {
            e.ToTable(Table("CompatibilityRelationships"));
            e.HasKey(x => x.CompatibilityRelationshipId);
            e.Property(x => x.RelationshipTypeCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.OutcomeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Rationale).HasMaxLength(2000);
            e.HasOne(x => x.SubjectProduct).WithMany(x => x.OutgoingCompatibility)
                .HasForeignKey(x => x.SubjectProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TargetProduct).WithMany(x => x.IncomingCompatibility)
                .HasForeignKey(x => x.TargetProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Source).WithMany()
                .HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Rule).WithMany(x => x.Relationships)
                .HasForeignKey(x => x.RuleId).OnDelete(DeleteBehavior.Restrict);
            // Multiple attributable assertions per pair are legitimate (no unconditional dedupe key).
            e.HasIndex(x => new { x.SubjectProductId, x.TargetProductId, x.RelationshipTypeCode })
                .HasDatabaseName("IX_Compatibility_Subject_Target_Type");
        });

        b.Entity<CompatibilityCondition>(e =>
        {
            e.ToTable(Table("CompatibilityConditions"));
            e.HasKey(x => x.CompatibilityConditionId);
            e.Property(x => x.ConditionCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            e.HasOne(x => x.CompatibilityRelationship).WithMany(x => x.Conditions)
                .HasForeignKey(x => x.CompatibilityRelationshipId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureMarketplace(ModelBuilder b)
    {
        b.Entity<ResaleListing>(e =>
        {
            e.ToTable(Table("ResaleListings"));
            e.HasKey(x => x.ResaleListingId);
            e.Property(x => x.StatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Title).HasMaxLength(300).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.AskingPrice).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            e.Property(x => x.SellerConditionGradeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.SealConditionCode).HasMaxLength(32).IsRequired()
                .HasDefaultValue(SealConditionCodes.NotApplicable);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.ProductAsset).WithMany(x => x.Listings)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Seller).WithMany()
                .HasForeignKey(x => x.SellerUserId).OnDelete(DeleteBehavior.Restrict);
            // AK: an asset and creation instant identify a listing.
            e.HasIndex(x => new { x.ProductAssetId, x.CreatedAt })
                .HasDatabaseName("AK_ResaleListing_Asset_Created");
            e.HasIndex(x => new { x.StatusCode, x.PublishedAt });
            e.HasIndex(x => x.SellerUserId);
        });

        b.Entity<ListingPhoto>(e =>
        {
            e.ToTable(Table("ListingPhotos"));
            e.HasKey(x => x.ListingPhotoId);
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            e.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            e.Property(x => x.Content).HasColumnType("varbinary(max)").IsRequired();
            e.HasOne(x => x.ResaleListing).WithMany(x => x.Photos)
                .HasForeignKey(x => x.ResaleListingId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ResaleListingId, x.DisplayOrder });
        });

        b.Entity<ListingStatusEvent>(e =>
        {
            e.ToTable(Table("ListingStatusEvents"));
            e.HasKey(x => x.ListingStatusEventId);
            e.Property(x => x.FromStatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.ToStatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasOne(x => x.ResaleListing).WithMany(x => x.StatusEvents)
                .HasForeignKey(x => x.ResaleListingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Actor).WithMany()
                .HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ResaleListingId, x.OccurredAt });
        });

        b.Entity<ListingEligibilityAssessment>(e =>
        {
            e.ToTable(Table("ListingEligibilityAssessments"));
            e.HasKey(x => x.ListingEligibilityAssessmentId);
            e.Property(x => x.OutcomeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Detail).HasMaxLength(4000);
            e.HasOne(x => x.ResaleListing).WithMany(x => x.EligibilityAssessments)
                .HasForeignKey(x => x.ResaleListingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ProductAsset).WithMany()
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssessedBy).WithMany()
                .HasForeignKey(x => x.AssessedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ResaleListingId, x.AssessedAt });
        });

        b.Entity<BlockingCondition>(e =>
        {
            e.ToTable(Table("BlockingConditions"));
            e.HasKey(x => x.BlockingConditionId);
            e.Property(x => x.ConditionTypeCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.HasOne(x => x.ProductAsset).WithMany(x => x.BlockingConditions)
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ResaleListing).WithMany()
                .HasForeignKey(x => x.ResaleListingId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RaisedBy).WithMany()
                .HasForeignKey(x => x.RaisedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProductAssetId, x.IsBlocking, x.ResolvedAt });
        });

        b.Entity<PriceRecord>(e =>
        {
            e.ToTable(Table("PriceRecords"));
            e.HasKey(x => x.PriceRecordId);
            e.Property(x => x.PriceTypeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            e.Property(x => x.SourceReference).HasMaxLength(500);
            e.HasOne(x => x.ResaleListing).WithMany(x => x.PriceRecords)
                .HasForeignKey(x => x.ResaleListingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany()
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.PriceTypeCode, x.RecordedAt });
        });

        b.Entity<EligibilityEvidenceBasis>(e =>
        {
            e.ToTable(Table("EligibilityEvidenceBasis"));
            e.HasKey(x => new { x.ListingEligibilityAssessmentId, x.EvidenceAssessmentId });
            e.HasOne(x => x.ListingEligibilityAssessment).WithMany(x => x.EvidenceBasis)
                .HasForeignKey(x => x.ListingEligibilityAssessmentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.EvidenceAssessment).WithMany()
                .HasForeignKey(x => x.EvidenceAssessmentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<EligibilityOwnershipBasis>(e =>
        {
            e.ToTable(Table("EligibilityOwnershipBasis"));
            e.HasKey(x => new { x.ListingEligibilityAssessmentId, x.OwnershipValidationId });
            e.HasOne(x => x.ListingEligibilityAssessment).WithMany(x => x.OwnershipBasis)
                .HasForeignKey(x => x.ListingEligibilityAssessmentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.OwnershipValidation).WithMany()
                .HasForeignKey(x => x.OwnershipValidationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<EligibilityConditionBasis>(e =>
        {
            e.ToTable(Table("EligibilityConditionBasis"));
            e.HasKey(x => new { x.ListingEligibilityAssessmentId, x.ConditionAssessmentId });
            e.HasOne(x => x.ListingEligibilityAssessment).WithMany(x => x.ConditionBasis)
                .HasForeignKey(x => x.ListingEligibilityAssessmentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ConditionAssessment).WithMany()
                .HasForeignKey(x => x.ConditionAssessmentId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureDecisionSupport(ModelBuilder b)
    {
        b.Entity<DecisionCriterion>(e =>
        {
            e.ToTable(Table("DecisionCriteria"));
            e.HasKey(x => x.DecisionCriterionId);
            e.Property(x => x.CriterionCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.DirectionCode).HasMaxLength(32).IsRequired();
            e.HasIndex(x => x.CriterionCode).IsUnique().HasDatabaseName("AK_DecisionCriterion_Code");
        });

        b.Entity<ScoringRule>(e =>
        {
            e.ToTable(Table("ScoringRules"));
            e.HasKey(x => x.ScoringRuleId);
            e.Property(x => x.RuleCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.HasIndex(x => x.RuleCode).IsUnique().HasDatabaseName("AK_ScoringRule_Code");
        });

        b.Entity<RuleVersion>(e =>
        {
            e.ToTable(Table("RuleVersions"));
            e.HasKey(x => x.RuleVersionId);
            e.Property(x => x.VersionLabel).HasMaxLength(32).IsRequired();
            e.Property(x => x.FormulaDescription).HasMaxLength(2000);
            e.HasOne(x => x.ScoringRule).WithMany(x => x.Versions)
                .HasForeignKey(x => x.ScoringRuleId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ScoringRuleId, x.VersionLabel }).IsUnique()
                .HasDatabaseName("AK_RuleVersion_Rule_Label");
        });

        b.Entity<CriterionWeight>(e =>
        {
            e.ToTable(Table("CriterionWeights"));
            e.HasKey(x => new { x.RuleVersionId, x.DecisionCriterionId });
            e.Property(x => x.Weight).HasPrecision(9, 4);
            e.HasOne(x => x.RuleVersion).WithMany(x => x.Weights)
                .HasForeignKey(x => x.RuleVersionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.DecisionCriterion).WithMany(x => x.Weights)
                .HasForeignKey(x => x.DecisionCriterionId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_CriterionWeight_NonNegative", "[Weight] >= 0"));
        });

        b.Entity<DecisionRequest>(e =>
        {
            e.ToTable(Table("DecisionRequests"));
            e.HasKey(x => x.DecisionRequestId);
            e.Property(x => x.IntentText).HasMaxLength(4000);
            e.Property(x => x.BudgetMaximum).HasPrecision(18, 2);
            e.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
            e.HasOne(x => x.RequestedBy).WithMany()
                .HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RuleVersion).WithMany()
                .HasForeignKey(x => x.RuleVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.RequestedByUserId, x.CreatedAt });
        });

        b.Entity<DecisionRequestCandidateProduct>(e =>
        {
            e.ToTable(Table("DecisionRequestCandidateProducts"));
            e.HasKey(x => new { x.DecisionRequestId, x.CandidateSequence });
            e.HasOne(x => x.DecisionRequest).WithMany(x => x.CandidateProducts)
                .HasForeignKey(x => x.DecisionRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany()
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<DecisionRequestCandidateAsset>(e =>
        {
            e.ToTable(Table("DecisionRequestCandidateAssets"));
            e.HasKey(x => new { x.DecisionRequestId, x.CandidateSequence });
            e.HasOne(x => x.DecisionRequest).WithMany(x => x.CandidateAssets)
                .HasForeignKey(x => x.DecisionRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ProductAsset).WithMany()
                .HasForeignKey(x => x.ProductAssetId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<DecisionResult>(e =>
        {
            e.ToTable(Table("DecisionResults"));
            e.HasKey(x => x.DecisionResultId);
            e.Property(x => x.RecommendedCandidateCode).HasMaxLength(64);
            e.Property(x => x.Summary).HasMaxLength(2000);
            e.HasOne(x => x.DecisionRequest).WithMany(x => x.Results)
                .HasForeignKey(x => x.DecisionRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.RuleVersion).WithMany(x => x.Results)
                .HasForeignKey(x => x.RuleVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.DecisionRequestId);
        });

        b.Entity<DecisionResultItem>(e =>
        {
            e.ToTable(Table("DecisionResultItems"));
            e.HasKey(x => new { x.DecisionResultId, x.CandidateSequence });
            e.Property(x => x.Score).HasPrecision(9, 4);
            e.Property(x => x.ScoreBreakdownJson).HasColumnType("nvarchar(max)").IsRequired();
            e.HasOne(x => x.DecisionResult).WithMany(x => x.Items)
                .HasForeignKey(x => x.DecisionResultId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany()
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.DecisionResultId, x.Rank });
        });

        b.Entity<DecisionExplanation>(e =>
        {
            e.ToTable(Table("DecisionExplanations"));
            e.HasKey(x => x.DecisionExplanationId);
            e.Property(x => x.ProducerTypeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.Content).HasMaxLength(8000).IsRequired();
            e.HasOne(x => x.DecisionResult).WithMany(x => x.Explanations)
                .HasForeignKey(x => x.DecisionResultId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.DecisionResultId);
        });

        b.Entity<SavedComparison>(e =>
        {
            e.ToTable(Table("SavedComparisons"));
            e.HasKey(x => x.SavedComparisonId);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.User).WithMany()
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        b.Entity<SavedComparisonItem>(e =>
        {
            e.ToTable(Table("SavedComparisonItems"));
            e.HasKey(x => new { x.SavedComparisonId, x.DisplaySequence });
            e.HasOne(x => x.SavedComparison).WithMany(x => x.Items)
                .HasForeignKey(x => x.SavedComparisonId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany()
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAudit(ModelBuilder b)
    {
        b.Entity<AuditRecord>(e =>
        {
            e.ToTable(Table("AuditRecords"));
            e.HasKey(x => x.AuditRecordId);
            e.Property(x => x.Action).HasMaxLength(120).IsRequired();
            e.Property(x => x.TargetType).HasMaxLength(60).IsRequired();
            e.Property(x => x.TargetId).HasMaxLength(120);
            e.Property(x => x.Outcome).HasMaxLength(32).IsRequired();
            e.Property(x => x.CorrelationId).HasMaxLength(120);
            e.Property(x => x.MetadataJson).HasColumnType("nvarchar(max)");

            // Append-only: audit rows are never updated or deleted by the application.
            e.HasIndex(x => new { x.EventAt });
            e.HasIndex(x => new { x.TargetType, x.TargetId, x.EventAt });
            // IX-40: actor audit trail.
            e.HasIndex(x => new { x.ActorUserId, x.EventAt });
            e.HasOne<User>().WithMany()
                .HasForeignKey(x => x.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        });
    }

    private static void ConfigureCommerce(ModelBuilder b)
    {
        b.Entity<Cart>(e =>
        {
            e.ToTable(Table("Carts"));
            e.HasKey(x => x.CartId);
            e.Property(x => x.StatusCode).HasMaxLength(32).IsRequired();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.StatusCode }).HasDatabaseName("IX_Cart_User_Status");
        });

        b.Entity<CartItem>(e =>
        {
            e.ToTable(Table("CartItems"));
            e.HasKey(x => x.CartItemId);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.HasOne(x => x.Cart).WithMany(x => x.Items).HasForeignKey(x => x.CartId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Offer).WithMany().HasForeignKey(x => x.ProductOfferId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.CartId, x.ProductId }).IsUnique();
        });

        b.Entity<Order>(e =>
        {
            e.ToTable(Table("Orders"));
            e.HasKey(x => x.OrderId);
            e.Property(x => x.StatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
            e.Property(x => x.PaymentMethodCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.DeliveryAddress).HasMaxLength(500);
            e.Property(x => x.CurrencyCode).HasMaxLength(12).IsRequired();
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.IdempotencyKey })
                .IsUnique()
                .HasFilter("[IdempotencyKey] <> ''")
                .HasDatabaseName("UQ_Order_User_IdempotencyKey");
            e.HasIndex(x => x.ResaleListingId).HasDatabaseName("IX_Order_ResaleListing");
        });

        b.Entity<OrderItem>(e =>
        {
            e.ToTable(Table("OrderItems"));
            e.HasKey(x => x.OrderItemId);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.HasOne(x => x.Order).WithMany(x => x.Items).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<PaymentAttempt>(e =>
        {
            e.ToTable(Table("PaymentAttempts"));
            e.HasKey(x => x.PaymentAttemptId);
            e.Property(x => x.ProviderCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.StatusCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.CurrencyCode).HasMaxLength(12).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.ProviderReference).HasMaxLength(200);
            e.Property(x => x.FailureReason).HasMaxLength(500);
            e.HasOne(x => x.Order).WithMany(x => x.PaymentAttempts).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.ProviderReference)
                .IsUnique()
                .HasFilter("[ProviderReference] IS NOT NULL")
                .HasDatabaseName("UQ_PaymentAttempt_ProviderReference");
        });
    }
}
