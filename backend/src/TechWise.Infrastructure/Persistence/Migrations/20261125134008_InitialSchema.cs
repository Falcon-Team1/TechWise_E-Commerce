using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechWise.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dbo");

            migrationBuilder.CreateTable(
                name: "Categories",
                schema: "dbo",
                columns: table => new
                {
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ParentCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.CategoryId);
                    table.ForeignKey(
                        name: "FK_Categories_Categories_ParentCategoryId",
                        column: x => x.ParentCategoryId,
                        principalSchema: "dbo",
                        principalTable: "Categories",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompatibilityRules",
                schema: "dbo",
                columns: table => new
                {
                    CompatibilityRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    VersionLabel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompatibilityRules", x => x.CompatibilityRuleId);
                });

            migrationBuilder.CreateTable(
                name: "DecisionCriteria",
                schema: "dbo",
                columns: table => new
                {
                    DecisionCriterionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CriterionCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DirectionCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionCriteria", x => x.DecisionCriterionId);
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                schema: "dbo",
                columns: table => new
                {
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionCode = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.PermissionId);
                });

            migrationBuilder.CreateTable(
                name: "ProductSources",
                schema: "dbo",
                columns: table => new
                {
                    ProductSourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceTypeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PublisherName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RetrievedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductSources", x => x.ProductSourceId);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                schema: "dbo",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.RoleId);
                });

            migrationBuilder.CreateTable(
                name: "ScoringRules",
                schema: "dbo",
                columns: table => new
                {
                    ScoringRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoringRules", x => x.ScoringRuleId);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "dbo",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    AccountStatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSignInAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.UserId);
                });

            migrationBuilder.CreateTable(
                name: "AttributeDefinitions",
                schema: "dbo",
                columns: table => new
                {
                    AttributeDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrimaryCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttributeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ValueTypeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    UnitCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    IsFilterable = table.Column<bool>(type: "bit", nullable: false),
                    IsComparable = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttributeDefinitions", x => x.AttributeDefinitionId);
                    table.ForeignKey(
                        name: "FK_AttributeDefinitions_Categories_PrimaryCategoryId",
                        column: x => x.PrimaryCategoryId,
                        principalSchema: "dbo",
                        principalTable: "Categories",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvidenceRequirements",
                schema: "dbo",
                columns: table => new
                {
                    EvidenceRequirementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrimaryCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurposeCode = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    EvidenceTypeCode = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    PolicyReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsMandatory = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvidenceRequirements", x => x.EvidenceRequirementId);
                    table.ForeignKey(
                        name: "FK_EvidenceRequirements_Categories_PrimaryCategoryId",
                        column: x => x.PrimaryCategoryId,
                        principalSchema: "dbo",
                        principalTable: "Categories",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Products",
                schema: "dbo",
                columns: table => new
                {
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    BrandReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ModelNumber = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    StatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ReferencePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.ProductId);
                    table.ForeignKey(
                        name: "FK_Products_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "dbo",
                        principalTable: "Categories",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissionAssignments",
                schema: "dbo",
                columns: table => new
                {
                    RolePermissionAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissionAssignments", x => x.RolePermissionAssignmentId);
                    table.ForeignKey(
                        name: "FK_RolePermissionAssignments_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "dbo",
                        principalTable: "Permissions",
                        principalColumn: "PermissionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RolePermissionAssignments_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "dbo",
                        principalTable: "Roles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RuleVersions",
                schema: "dbo",
                columns: table => new
                {
                    RuleVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScoringRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionLabel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FormulaDescription = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RuleVersions", x => x.RuleVersionId);
                    table.ForeignKey(
                        name: "FK_RuleVersions_ScoringRules_ScoringRuleId",
                        column: x => x.ScoringRuleId,
                        principalSchema: "dbo",
                        principalTable: "ScoringRules",
                        principalColumn: "ScoringRuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuditRecords",
                schema: "dbo",
                columns: table => new
                {
                    AuditRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TargetType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    TargetId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    EventAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditRecords", x => x.AuditRecordId);
                    table.ForeignKey(
                        name: "FK_AuditRecords_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SavedComparisons",
                schema: "dbo",
                columns: table => new
                {
                    SavedComparisonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedComparisons", x => x.SavedComparisonId);
                    table.ForeignKey(
                        name: "FK_SavedComparisons_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserPreferences",
                schema: "dbo",
                columns: table => new
                {
                    UserPreferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreferenceType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PreferenceScope = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    PreferenceValue = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPreferences", x => x.UserPreferenceId);
                    table.ForeignKey(
                        name: "FK_UserPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserRoleAssignments",
                schema: "dbo",
                columns: table => new
                {
                    UserRoleAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRoleAssignments", x => x.UserRoleAssignmentId);
                    table.ForeignKey(
                        name: "FK_UserRoleAssignments_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "dbo",
                        principalTable: "Roles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRoleAssignments_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AttributeAllowedValues",
                schema: "dbo",
                columns: table => new
                {
                    AttributeDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AllowedValueCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttributeAllowedValues", x => new { x.AttributeDefinitionId, x.AllowedValueCode });
                    table.ForeignKey(
                        name: "FK_AttributeAllowedValues_AttributeDefinitions_AttributeDefinitionId",
                        column: x => x.AttributeDefinitionId,
                        principalSchema: "dbo",
                        principalTable: "AttributeDefinitions",
                        principalColumn: "AttributeDefinitionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CompatibilityRelationships",
                schema: "dbo",
                columns: table => new
                {
                    CompatibilityRelationshipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelationshipTypeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    OutcomeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Rationale = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompatibilityRelationships", x => x.CompatibilityRelationshipId);
                    table.ForeignKey(
                        name: "FK_CompatibilityRelationships_CompatibilityRules_RuleId",
                        column: x => x.RuleId,
                        principalSchema: "dbo",
                        principalTable: "CompatibilityRules",
                        principalColumn: "CompatibilityRuleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompatibilityRelationships_ProductSources_SourceId",
                        column: x => x.SourceId,
                        principalSchema: "dbo",
                        principalTable: "ProductSources",
                        principalColumn: "ProductSourceId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompatibilityRelationships_Products_SubjectProductId",
                        column: x => x.SubjectProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompatibilityRelationships_Products_TargetProductId",
                        column: x => x.TargetProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductAssets",
                schema: "dbo",
                columns: table => new
                {
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FirstAcquiredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RegisteredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ConditionGradeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductAssets", x => x.ProductAssetId);
                    table.ForeignKey(
                        name: "FK_ProductAssets_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductFacts",
                schema: "dbo",
                columns: table => new
                {
                    ProductFactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttributeDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TextValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    NumericValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    BooleanValue = table.Column<bool>(type: "bit", nullable: true),
                    UnitCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ProducerTypeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PrimarySourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConfidenceLevelCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    VerificationStatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    IsUnsourced = table.Column<bool>(type: "bit", nullable: false),
                    IsSuperseded = table.Column<bool>(type: "bit", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductFacts", x => x.ProductFactId);
                    table.ForeignKey(
                        name: "FK_ProductFacts_AttributeDefinitions_AttributeDefinitionId",
                        column: x => x.AttributeDefinitionId,
                        principalSchema: "dbo",
                        principalTable: "AttributeDefinitions",
                        principalColumn: "AttributeDefinitionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductFacts_ProductSources_PrimarySourceId",
                        column: x => x.PrimarySourceId,
                        principalSchema: "dbo",
                        principalTable: "ProductSources",
                        principalColumn: "ProductSourceId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductFacts_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProductVariants",
                schema: "dbo",
                columns: table => new
                {
                    ProductVariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VariantCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PriceDelta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductVariants", x => x.ProductVariantId);
                    table.ForeignKey(
                        name: "FK_ProductVariants_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CriterionWeights",
                schema: "dbo",
                columns: table => new
                {
                    RuleVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecisionCriterionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Weight = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CriterionWeights", x => new { x.RuleVersionId, x.DecisionCriterionId });
                    table.CheckConstraint("CK_CriterionWeight_NonNegative", "[Weight] >= 0");
                    table.ForeignKey(
                        name: "FK_CriterionWeights_DecisionCriteria_DecisionCriterionId",
                        column: x => x.DecisionCriterionId,
                        principalSchema: "dbo",
                        principalTable: "DecisionCriteria",
                        principalColumn: "DecisionCriterionId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CriterionWeights_RuleVersions_RuleVersionId",
                        column: x => x.RuleVersionId,
                        principalSchema: "dbo",
                        principalTable: "RuleVersions",
                        principalColumn: "RuleVersionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DecisionRequests",
                schema: "dbo",
                columns: table => new
                {
                    DecisionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IntentText = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    RuleVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BudgetMaximum = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionRequests", x => x.DecisionRequestId);
                    table.ForeignKey(
                        name: "FK_DecisionRequests_RuleVersions_RuleVersionId",
                        column: x => x.RuleVersionId,
                        principalSchema: "dbo",
                        principalTable: "RuleVersions",
                        principalColumn: "RuleVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisionRequests_Users_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SavedComparisonItems",
                schema: "dbo",
                columns: table => new
                {
                    SavedComparisonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DisplaySequence = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedComparisonItems", x => new { x.SavedComparisonId, x.DisplaySequence });
                    table.ForeignKey(
                        name: "FK_SavedComparisonItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SavedComparisonItems_SavedComparisons_SavedComparisonId",
                        column: x => x.SavedComparisonId,
                        principalSchema: "dbo",
                        principalTable: "SavedComparisons",
                        principalColumn: "SavedComparisonId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CompatibilityConditions",
                schema: "dbo",
                columns: table => new
                {
                    CompatibilityConditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompatibilityRelationshipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConditionCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CompatibilityRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompatibilityConditions", x => x.CompatibilityConditionId);
                    table.ForeignKey(
                        name: "FK_CompatibilityConditions_CompatibilityRelationships_CompatibilityRelationshipId",
                        column: x => x.CompatibilityRelationshipId,
                        principalSchema: "dbo",
                        principalTable: "CompatibilityRelationships",
                        principalColumn: "CompatibilityRelationshipId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CompatibilityConditions_CompatibilityRules_CompatibilityRuleId",
                        column: x => x.CompatibilityRuleId,
                        principalSchema: "dbo",
                        principalTable: "CompatibilityRules",
                        principalColumn: "CompatibilityRuleId");
                });

            migrationBuilder.CreateTable(
                name: "ConditionAssessments",
                schema: "dbo",
                columns: table => new
                {
                    ConditionAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssessedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GradeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsSuperseded = table.Column<bool>(type: "bit", nullable: false),
                    AssessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConditionAssessments", x => x.ConditionAssessmentId);
                    table.ForeignKey(
                        name: "FK_ConditionAssessments_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConditionAssessments_Users_AssessedByUserId",
                        column: x => x.AssessedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConditionClaims",
                schema: "dbo",
                columns: table => new
                {
                    ConditionClaimId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimedGradeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Statement = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ClaimedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConditionClaims", x => x.ConditionClaimId);
                    table.ForeignKey(
                        name: "FK_ConditionClaims_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConditionClaims_Users_ClaimedByUserId",
                        column: x => x.ClaimedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductAssetIdentifiers",
                schema: "dbo",
                columns: table => new
                {
                    ProductAssetIdentifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IdentifierTypeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IdentifierValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductAssetIdentifiers", x => x.ProductAssetIdentifierId);
                    table.ForeignKey(
                        name: "FK_ProductAssetIdentifiers_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Purchases",
                schema: "dbo",
                columns: table => new
                {
                    PurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaserUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcquisitionChannelCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExternalOrderReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    PurchasedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Purchases", x => x.PurchaseId);
                    table.ForeignKey(
                        name: "FK_Purchases_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Purchases_Users_PurchaserUserId",
                        column: x => x.PurchaserUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResaleListings",
                schema: "dbo",
                columns: table => new
                {
                    ResaleListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SellerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AskingPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    SellerConditionGradeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResaleListings", x => x.ResaleListingId);
                    table.ForeignKey(
                        name: "FK_ResaleListings_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResaleListings_Users_SellerUserId",
                        column: x => x.SellerUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reviews",
                schema: "dbo",
                columns: table => new
                {
                    ReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AuthorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Body = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    IsVerifiedOwnership = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.ReviewId);
                    table.CheckConstraint("CK_Review_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_Reviews_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Reviews_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Reviews_Users_AuthorUserId",
                        column: x => x.AuthorUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UsageRecords",
                schema: "dbo",
                columns: table => new
                {
                    UsageRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsageMetricCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    UnitCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageRecords", x => x.UsageRecordId);
                    table.ForeignKey(
                        name: "FK_UsageRecords_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UsageRecords_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InformationConflicts",
                schema: "dbo",
                columns: table => new
                {
                    InformationConflictId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductFactAId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductFactBId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ResolutionStatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    DetectedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InformationConflicts", x => x.InformationConflictId);
                    table.ForeignKey(
                        name: "FK_InformationConflicts_ProductFacts_ProductFactAId",
                        column: x => x.ProductFactAId,
                        principalSchema: "dbo",
                        principalTable: "ProductFacts",
                        principalColumn: "ProductFactId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InformationConflicts_ProductFacts_ProductFactBId",
                        column: x => x.ProductFactBId,
                        principalSchema: "dbo",
                        principalTable: "ProductFacts",
                        principalColumn: "ProductFactId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DecisionRequestCandidateAssets",
                schema: "dbo",
                columns: table => new
                {
                    DecisionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CandidateSequence = table.Column<int>(type: "int", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionRequestCandidateAssets", x => new { x.DecisionRequestId, x.CandidateSequence });
                    table.ForeignKey(
                        name: "FK_DecisionRequestCandidateAssets_DecisionRequests_DecisionRequestId",
                        column: x => x.DecisionRequestId,
                        principalSchema: "dbo",
                        principalTable: "DecisionRequests",
                        principalColumn: "DecisionRequestId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DecisionRequestCandidateAssets_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DecisionRequestCandidateProducts",
                schema: "dbo",
                columns: table => new
                {
                    DecisionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CandidateSequence = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionRequestCandidateProducts", x => new { x.DecisionRequestId, x.CandidateSequence });
                    table.ForeignKey(
                        name: "FK_DecisionRequestCandidateProducts_DecisionRequests_DecisionRequestId",
                        column: x => x.DecisionRequestId,
                        principalSchema: "dbo",
                        principalTable: "DecisionRequests",
                        principalColumn: "DecisionRequestId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DecisionRequestCandidateProducts_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DecisionResults",
                schema: "dbo",
                columns: table => new
                {
                    DecisionResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecisionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecommendedCandidateCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ComputedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionResults", x => x.DecisionResultId);
                    table.ForeignKey(
                        name: "FK_DecisionResults_DecisionRequests_DecisionRequestId",
                        column: x => x.DecisionRequestId,
                        principalSchema: "dbo",
                        principalTable: "DecisionRequests",
                        principalColumn: "DecisionRequestId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DecisionResults_RuleVersions_RuleVersionId",
                        column: x => x.RuleVersionId,
                        principalSchema: "dbo",
                        principalTable: "RuleVersions",
                        principalColumn: "RuleVersionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BlockingConditions",
                schema: "dbo",
                columns: table => new
                {
                    BlockingConditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResaleListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConditionTypeCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsBlocking = table.Column<bool>(type: "bit", nullable: false),
                    RaisedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RaisedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlockingConditions", x => x.BlockingConditionId);
                    table.ForeignKey(
                        name: "FK_BlockingConditions_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BlockingConditions_ResaleListings_ResaleListingId",
                        column: x => x.ResaleListingId,
                        principalSchema: "dbo",
                        principalTable: "ResaleListings",
                        principalColumn: "ResaleListingId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BlockingConditions_Users_RaisedByUserId",
                        column: x => x.RaisedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvidenceSubmissions",
                schema: "dbo",
                columns: table => new
                {
                    EvidenceSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResaleListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurposeCode = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    ReviewStatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvidenceSubmissions", x => x.EvidenceSubmissionId);
                    table.ForeignKey(
                        name: "FK_EvidenceSubmissions_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvidenceSubmissions_ResaleListings_ResaleListingId",
                        column: x => x.ResaleListingId,
                        principalSchema: "dbo",
                        principalTable: "ResaleListings",
                        principalColumn: "ResaleListingId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvidenceSubmissions_Users_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ListingEligibilityAssessments",
                schema: "dbo",
                columns: table => new
                {
                    ListingEligibilityAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResaleListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutcomeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    IsSuperseded = table.Column<bool>(type: "bit", nullable: false),
                    AssessedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingEligibilityAssessments", x => x.ListingEligibilityAssessmentId);
                    table.ForeignKey(
                        name: "FK_ListingEligibilityAssessments_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ListingEligibilityAssessments_ResaleListings_ResaleListingId",
                        column: x => x.ResaleListingId,
                        principalSchema: "dbo",
                        principalTable: "ResaleListings",
                        principalColumn: "ResaleListingId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ListingEligibilityAssessments_Users_AssessedByUserId",
                        column: x => x.AssessedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ListingStatusEvents",
                schema: "dbo",
                columns: table => new
                {
                    ListingStatusEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResaleListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ToStatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingStatusEvents", x => x.ListingStatusEventId);
                    table.ForeignKey(
                        name: "FK_ListingStatusEvents_ResaleListings_ResaleListingId",
                        column: x => x.ResaleListingId,
                        principalSchema: "dbo",
                        principalTable: "ResaleListings",
                        principalColumn: "ResaleListingId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ListingStatusEvents_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PriceRecords",
                schema: "dbo",
                columns: table => new
                {
                    PriceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResaleListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceTypeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceRecords", x => x.PriceRecordId);
                    table.ForeignKey(
                        name: "FK_PriceRecords_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PriceRecords_ResaleListings_ResaleListingId",
                        column: x => x.ResaleListingId,
                        principalSchema: "dbo",
                        principalTable: "ResaleListings",
                        principalColumn: "ResaleListingId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DecisionExplanations",
                schema: "dbo",
                columns: table => new
                {
                    DecisionExplanationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecisionResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProducerTypeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    IsAuthoritative = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionExplanations", x => x.DecisionExplanationId);
                    table.ForeignKey(
                        name: "FK_DecisionExplanations_DecisionResults_DecisionResultId",
                        column: x => x.DecisionResultId,
                        principalSchema: "dbo",
                        principalTable: "DecisionResults",
                        principalColumn: "DecisionResultId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DecisionResultItems",
                schema: "dbo",
                columns: table => new
                {
                    DecisionResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CandidateSequence = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rank = table.Column<int>(type: "int", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    ScoreBreakdownJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionResultItems", x => new { x.DecisionResultId, x.CandidateSequence });
                    table.ForeignKey(
                        name: "FK_DecisionResultItems_DecisionResults_DecisionResultId",
                        column: x => x.DecisionResultId,
                        principalSchema: "dbo",
                        principalTable: "DecisionResults",
                        principalColumn: "DecisionResultId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DecisionResultItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "dbo",
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvidenceAssessments",
                schema: "dbo",
                columns: table => new
                {
                    EvidenceAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssessedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OutcomeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ConfidenceLevelCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsSuperseded = table.Column<bool>(type: "bit", nullable: false),
                    AssessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvidenceAssessments", x => x.EvidenceAssessmentId);
                    table.ForeignKey(
                        name: "FK_EvidenceAssessments_EvidenceSubmissions_EvidenceSubmissionId",
                        column: x => x.EvidenceSubmissionId,
                        principalSchema: "dbo",
                        principalTable: "EvidenceSubmissions",
                        principalColumn: "EvidenceSubmissionId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EvidenceAssessments_Users_AssessedByUserId",
                        column: x => x.AssessedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvidenceItems",
                schema: "dbo",
                columns: table => new
                {
                    EvidenceItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceTypeCode = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    StorageReference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UploadedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvidenceItems", x => x.EvidenceItemId);
                    table.ForeignKey(
                        name: "FK_EvidenceItems_EvidenceSubmissions_EvidenceSubmissionId",
                        column: x => x.EvidenceSubmissionId,
                        principalSchema: "dbo",
                        principalTable: "EvidenceSubmissions",
                        principalColumn: "EvidenceSubmissionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FactEvidenceLinks",
                schema: "dbo",
                columns: table => new
                {
                    ProductFactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FactEvidenceLinks", x => new { x.ProductFactId, x.EvidenceSubmissionId });
                    table.ForeignKey(
                        name: "FK_FactEvidenceLinks_EvidenceSubmissions_EvidenceSubmissionId",
                        column: x => x.EvidenceSubmissionId,
                        principalSchema: "dbo",
                        principalTable: "EvidenceSubmissions",
                        principalColumn: "EvidenceSubmissionId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FactEvidenceLinks_ProductFacts_ProductFactId",
                        column: x => x.ProductFactId,
                        principalSchema: "dbo",
                        principalTable: "ProductFacts",
                        principalColumn: "ProductFactId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionRequirementLinks",
                schema: "dbo",
                columns: table => new
                {
                    EvidenceSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceRequirementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionRequirementLinks", x => new { x.EvidenceSubmissionId, x.EvidenceRequirementId });
                    table.ForeignKey(
                        name: "FK_SubmissionRequirementLinks_EvidenceRequirements_EvidenceRequirementId",
                        column: x => x.EvidenceRequirementId,
                        principalSchema: "dbo",
                        principalTable: "EvidenceRequirements",
                        principalColumn: "EvidenceRequirementId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SubmissionRequirementLinks_EvidenceSubmissions_EvidenceSubmissionId",
                        column: x => x.EvidenceSubmissionId,
                        principalSchema: "dbo",
                        principalTable: "EvidenceSubmissions",
                        principalColumn: "EvidenceSubmissionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EligibilityConditionBasis",
                schema: "dbo",
                columns: table => new
                {
                    ListingEligibilityAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConditionAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EligibilityConditionBasis", x => new { x.ListingEligibilityAssessmentId, x.ConditionAssessmentId });
                    table.ForeignKey(
                        name: "FK_EligibilityConditionBasis_ConditionAssessments_ConditionAssessmentId",
                        column: x => x.ConditionAssessmentId,
                        principalSchema: "dbo",
                        principalTable: "ConditionAssessments",
                        principalColumn: "ConditionAssessmentId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EligibilityConditionBasis_ListingEligibilityAssessments_ListingEligibilityAssessmentId",
                        column: x => x.ListingEligibilityAssessmentId,
                        principalSchema: "dbo",
                        principalTable: "ListingEligibilityAssessments",
                        principalColumn: "ListingEligibilityAssessmentId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EligibilityEvidenceBasis",
                schema: "dbo",
                columns: table => new
                {
                    ListingEligibilityAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EligibilityEvidenceBasis", x => new { x.ListingEligibilityAssessmentId, x.EvidenceAssessmentId });
                    table.ForeignKey(
                        name: "FK_EligibilityEvidenceBasis_EvidenceAssessments_EvidenceAssessmentId",
                        column: x => x.EvidenceAssessmentId,
                        principalSchema: "dbo",
                        principalTable: "EvidenceAssessments",
                        principalColumn: "EvidenceAssessmentId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EligibilityEvidenceBasis_ListingEligibilityAssessments_ListingEligibilityAssessmentId",
                        column: x => x.ListingEligibilityAssessmentId,
                        principalSchema: "dbo",
                        principalTable: "ListingEligibilityAssessments",
                        principalColumn: "ListingEligibilityAssessmentId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EligibilityOwnershipBasis",
                schema: "dbo",
                columns: table => new
                {
                    ListingEligibilityAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnershipValidationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EligibilityOwnershipBasis", x => new { x.ListingEligibilityAssessmentId, x.OwnershipValidationId });
                    table.ForeignKey(
                        name: "FK_EligibilityOwnershipBasis_ListingEligibilityAssessments_ListingEligibilityAssessmentId",
                        column: x => x.ListingEligibilityAssessmentId,
                        principalSchema: "dbo",
                        principalTable: "ListingEligibilityAssessments",
                        principalColumn: "ListingEligibilityAssessmentId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OwnershipPeriods",
                schema: "dbo",
                columns: table => new
                {
                    OwnershipPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodStartAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PeriodEndAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OriginatingPurchaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpeningTransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnershipPeriods", x => x.OwnershipPeriodId);
                    table.ForeignKey(
                        name: "FK_OwnershipPeriods_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnershipPeriods_Purchases_OriginatingPurchaseId",
                        column: x => x.OriginatingPurchaseId,
                        principalSchema: "dbo",
                        principalTable: "Purchases",
                        principalColumn: "PurchaseId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnershipPeriods_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OwnershipTransfers",
                schema: "dbo",
                columns: table => new
                {
                    OwnershipTransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PriorOwnershipPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NewOwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransferredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StatusCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ResaleListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnershipTransfers", x => x.OwnershipTransferId);
                    table.ForeignKey(
                        name: "FK_OwnershipTransfers_OwnershipPeriods_PriorOwnershipPeriodId",
                        column: x => x.PriorOwnershipPeriodId,
                        principalSchema: "dbo",
                        principalTable: "OwnershipPeriods",
                        principalColumn: "OwnershipPeriodId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnershipTransfers_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnershipTransfers_Users_NewOwnerUserId",
                        column: x => x.NewOwnerUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OwnershipValidations",
                schema: "dbo",
                columns: table => new
                {
                    OwnershipValidationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnershipPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValidatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OutcomeCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ValidatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnershipValidations", x => x.OwnershipValidationId);
                    table.ForeignKey(
                        name: "FK_OwnershipValidations_OwnershipPeriods_OwnershipPeriodId",
                        column: x => x.OwnershipPeriodId,
                        principalSchema: "dbo",
                        principalTable: "OwnershipPeriods",
                        principalColumn: "OwnershipPeriodId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnershipValidations_ProductAssets_ProductAssetId",
                        column: x => x.ProductAssetId,
                        principalSchema: "dbo",
                        principalTable: "ProductAssets",
                        principalColumn: "ProductAssetId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnershipValidations_Users_ValidatedByUserId",
                        column: x => x.ValidatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ValidationEvidenceLinks",
                schema: "dbo",
                columns: table => new
                {
                    OwnershipValidationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceSubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ValidationEvidenceLinks", x => new { x.OwnershipValidationId, x.EvidenceSubmissionId });
                    table.ForeignKey(
                        name: "FK_ValidationEvidenceLinks_EvidenceSubmissions_EvidenceSubmissionId",
                        column: x => x.EvidenceSubmissionId,
                        principalSchema: "dbo",
                        principalTable: "EvidenceSubmissions",
                        principalColumn: "EvidenceSubmissionId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ValidationEvidenceLinks_OwnershipValidations_OwnershipValidationId",
                        column: x => x.OwnershipValidationId,
                        principalSchema: "dbo",
                        principalTable: "OwnershipValidations",
                        principalColumn: "OwnershipValidationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "AK_AttributeDefinition_Category_Code",
                schema: "dbo",
                table: "AttributeDefinitions",
                columns: new[] { "PrimaryCategoryId", "AttributeCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditRecords_ActorUserId_EventAt",
                schema: "dbo",
                table: "AuditRecords",
                columns: new[] { "ActorUserId", "EventAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditRecords_EventAt",
                schema: "dbo",
                table: "AuditRecords",
                column: "EventAt");

            migrationBuilder.CreateIndex(
                name: "IX_AuditRecords_TargetType_TargetId_EventAt",
                schema: "dbo",
                table: "AuditRecords",
                columns: new[] { "TargetType", "TargetId", "EventAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BlockingConditions_ProductAssetId_IsBlocking_ResolvedAt",
                schema: "dbo",
                table: "BlockingConditions",
                columns: new[] { "ProductAssetId", "IsBlocking", "ResolvedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BlockingConditions_RaisedByUserId",
                schema: "dbo",
                table: "BlockingConditions",
                column: "RaisedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BlockingConditions_ResaleListingId",
                schema: "dbo",
                table: "BlockingConditions",
                column: "ResaleListingId");

            migrationBuilder.CreateIndex(
                name: "AK_Category_CategoryCode",
                schema: "dbo",
                table: "Categories",
                column: "CategoryCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Categories_ParentCategoryId",
                schema: "dbo",
                table: "Categories",
                column: "ParentCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_CompatibilityConditions_CompatibilityRelationshipId",
                schema: "dbo",
                table: "CompatibilityConditions",
                column: "CompatibilityRelationshipId");

            migrationBuilder.CreateIndex(
                name: "IX_CompatibilityConditions_CompatibilityRuleId",
                schema: "dbo",
                table: "CompatibilityConditions",
                column: "CompatibilityRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_Compatibility_Subject_Target_Type",
                schema: "dbo",
                table: "CompatibilityRelationships",
                columns: new[] { "SubjectProductId", "TargetProductId", "RelationshipTypeCode" });

            migrationBuilder.CreateIndex(
                name: "IX_CompatibilityRelationships_RuleId",
                schema: "dbo",
                table: "CompatibilityRelationships",
                column: "RuleId");

            migrationBuilder.CreateIndex(
                name: "IX_CompatibilityRelationships_SourceId",
                schema: "dbo",
                table: "CompatibilityRelationships",
                column: "SourceId");

            migrationBuilder.CreateIndex(
                name: "IX_CompatibilityRelationships_TargetProductId",
                schema: "dbo",
                table: "CompatibilityRelationships",
                column: "TargetProductId");

            migrationBuilder.CreateIndex(
                name: "AK_CompatibilityRule_Code_Version",
                schema: "dbo",
                table: "CompatibilityRules",
                columns: new[] { "RuleCode", "VersionLabel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConditionAssessments_AssessedByUserId",
                schema: "dbo",
                table: "ConditionAssessments",
                column: "AssessedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ConditionAssessments_ProductAssetId_AssessedAt",
                schema: "dbo",
                table: "ConditionAssessments",
                columns: new[] { "ProductAssetId", "AssessedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ConditionClaims_ClaimedByUserId",
                schema: "dbo",
                table: "ConditionClaims",
                column: "ClaimedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ConditionClaims_ProductAssetId_ClaimedAt",
                schema: "dbo",
                table: "ConditionClaims",
                columns: new[] { "ProductAssetId", "ClaimedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CriterionWeights_DecisionCriterionId",
                schema: "dbo",
                table: "CriterionWeights",
                column: "DecisionCriterionId");

            migrationBuilder.CreateIndex(
                name: "AK_DecisionCriterion_Code",
                schema: "dbo",
                table: "DecisionCriteria",
                column: "CriterionCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DecisionExplanations_DecisionResultId",
                schema: "dbo",
                table: "DecisionExplanations",
                column: "DecisionResultId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionRequestCandidateAssets_ProductAssetId",
                schema: "dbo",
                table: "DecisionRequestCandidateAssets",
                column: "ProductAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionRequestCandidateProducts_ProductId",
                schema: "dbo",
                table: "DecisionRequestCandidateProducts",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionRequests_RequestedByUserId_CreatedAt",
                schema: "dbo",
                table: "DecisionRequests",
                columns: new[] { "RequestedByUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DecisionRequests_RuleVersionId",
                schema: "dbo",
                table: "DecisionRequests",
                column: "RuleVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionResultItems_DecisionResultId_Rank",
                schema: "dbo",
                table: "DecisionResultItems",
                columns: new[] { "DecisionResultId", "Rank" });

            migrationBuilder.CreateIndex(
                name: "IX_DecisionResultItems_ProductId",
                schema: "dbo",
                table: "DecisionResultItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionResults_DecisionRequestId",
                schema: "dbo",
                table: "DecisionResults",
                column: "DecisionRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionResults_RuleVersionId",
                schema: "dbo",
                table: "DecisionResults",
                column: "RuleVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_EligibilityConditionBasis_ConditionAssessmentId",
                schema: "dbo",
                table: "EligibilityConditionBasis",
                column: "ConditionAssessmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EligibilityEvidenceBasis_EvidenceAssessmentId",
                schema: "dbo",
                table: "EligibilityEvidenceBasis",
                column: "EvidenceAssessmentId");

            migrationBuilder.CreateIndex(
                name: "IX_EligibilityOwnershipBasis_OwnershipValidationId",
                schema: "dbo",
                table: "EligibilityOwnershipBasis",
                column: "OwnershipValidationId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceAssessments_AssessedByUserId",
                schema: "dbo",
                table: "EvidenceAssessments",
                column: "AssessedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceAssessments_EvidenceSubmissionId_AssessedAt",
                schema: "dbo",
                table: "EvidenceAssessments",
                columns: new[] { "EvidenceSubmissionId", "AssessedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItems_EvidenceSubmissionId",
                schema: "dbo",
                table: "EvidenceItems",
                column: "EvidenceSubmissionId");

            migrationBuilder.CreateIndex(
                name: "AK_EvidenceRequirement_Key",
                schema: "dbo",
                table: "EvidenceRequirements",
                columns: new[] { "PrimaryCategoryId", "PurposeCode", "EvidenceTypeCode", "PolicyReference" });

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceSubmissions_ProductAssetId_SubmittedAt",
                schema: "dbo",
                table: "EvidenceSubmissions",
                columns: new[] { "ProductAssetId", "SubmittedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceSubmissions_ResaleListingId_SubmittedAt",
                schema: "dbo",
                table: "EvidenceSubmissions",
                columns: new[] { "ResaleListingId", "SubmittedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceSubmissions_SubmittedByUserId",
                schema: "dbo",
                table: "EvidenceSubmissions",
                column: "SubmittedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FactEvidenceLinks_EvidenceSubmissionId",
                schema: "dbo",
                table: "FactEvidenceLinks",
                column: "EvidenceSubmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_InformationConflicts_ProductFactAId",
                schema: "dbo",
                table: "InformationConflicts",
                column: "ProductFactAId");

            migrationBuilder.CreateIndex(
                name: "IX_InformationConflicts_ProductFactBId",
                schema: "dbo",
                table: "InformationConflicts",
                column: "ProductFactBId");

            migrationBuilder.CreateIndex(
                name: "IX_ListingEligibilityAssessments_AssessedByUserId",
                schema: "dbo",
                table: "ListingEligibilityAssessments",
                column: "AssessedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ListingEligibilityAssessments_ProductAssetId",
                schema: "dbo",
                table: "ListingEligibilityAssessments",
                column: "ProductAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_ListingEligibilityAssessments_ResaleListingId_AssessedAt",
                schema: "dbo",
                table: "ListingEligibilityAssessments",
                columns: new[] { "ResaleListingId", "AssessedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ListingStatusEvents_ActorUserId",
                schema: "dbo",
                table: "ListingStatusEvents",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ListingStatusEvents_ResaleListingId_OccurredAt",
                schema: "dbo",
                table: "ListingStatusEvents",
                columns: new[] { "ResaleListingId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "AK_OwnershipPeriod_Asset_Start",
                schema: "dbo",
                table: "OwnershipPeriods",
                columns: new[] { "ProductAssetId", "PeriodStartAt" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "AK_OwnershipPeriod_OpeningTransfer",
                schema: "dbo",
                table: "OwnershipPeriods",
                column: "OpeningTransferId",
                unique: true,
                filter: "[OpeningTransferId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipPeriods_OriginatingPurchaseId",
                schema: "dbo",
                table: "OwnershipPeriods",
                column: "OriginatingPurchaseId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipPeriods_UserId_StatusCode",
                schema: "dbo",
                table: "OwnershipPeriods",
                columns: new[] { "UserId", "StatusCode" });

            migrationBuilder.CreateIndex(
                name: "UQ_OwnershipPeriod_ActivePerAsset",
                schema: "dbo",
                table: "OwnershipPeriods",
                column: "ProductAssetId",
                unique: true,
                filter: "[PeriodEndAt] IS NULL AND [StatusCode] = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipTransfers_NewOwnerUserId",
                schema: "dbo",
                table: "OwnershipTransfers",
                column: "NewOwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipTransfers_PriorOwnershipPeriodId",
                schema: "dbo",
                table: "OwnershipTransfers",
                column: "PriorOwnershipPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipTransfers_ProductAssetId_TransferredAt",
                schema: "dbo",
                table: "OwnershipTransfers",
                columns: new[] { "ProductAssetId", "TransferredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipTransfers_ResaleListingId",
                schema: "dbo",
                table: "OwnershipTransfers",
                column: "ResaleListingId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipValidations_OwnershipPeriodId",
                schema: "dbo",
                table: "OwnershipValidations",
                column: "OwnershipPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipValidations_ProductAssetId_ValidatedAt",
                schema: "dbo",
                table: "OwnershipValidations",
                columns: new[] { "ProductAssetId", "ValidatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipValidations_ValidatedByUserId",
                schema: "dbo",
                table: "OwnershipValidations",
                column: "ValidatedByUserId");

            migrationBuilder.CreateIndex(
                name: "AK_Permission_PermissionCode",
                schema: "dbo",
                table: "Permissions",
                column: "PermissionCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PriceRecords_PriceTypeCode_RecordedAt",
                schema: "dbo",
                table: "PriceRecords",
                columns: new[] { "PriceTypeCode", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceRecords_ProductId",
                schema: "dbo",
                table: "PriceRecords",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceRecords_ResaleListingId",
                schema: "dbo",
                table: "PriceRecords",
                column: "ResaleListingId");

            migrationBuilder.CreateIndex(
                name: "AK_ProductAssetIdentifier_Value",
                schema: "dbo",
                table: "ProductAssetIdentifiers",
                columns: new[] { "ProductAssetId", "IdentifierTypeCode", "IdentifierValue" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductAssets_ProductId_StatusCode",
                schema: "dbo",
                table: "ProductAssets",
                columns: new[] { "ProductId", "StatusCode" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductFact_Attribute_Numeric",
                schema: "dbo",
                table: "ProductFacts",
                columns: new[] { "AttributeDefinitionId", "NumericValue" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductFact_Product_Attribute",
                schema: "dbo",
                table: "ProductFacts",
                columns: new[] { "ProductId", "AttributeDefinitionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductFacts_PrimarySourceId",
                schema: "dbo",
                table: "ProductFacts",
                column: "PrimarySourceId");

            migrationBuilder.CreateIndex(
                name: "IX_Product_Brand_Model",
                schema: "dbo",
                table: "Products",
                columns: new[] { "BrandReference", "ModelNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId_StatusCode",
                schema: "dbo",
                table: "Products",
                columns: new[] { "CategoryId", "StatusCode" });

            migrationBuilder.CreateIndex(
                name: "AK_ProductSource_Reference",
                schema: "dbo",
                table: "ProductSources",
                columns: new[] { "SourceTypeCode", "SourceReference", "RetrievedAt" });

            migrationBuilder.CreateIndex(
                name: "AK_ProductVariant_Code",
                schema: "dbo",
                table: "ProductVariants",
                columns: new[] { "ProductId", "VariantCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Purchase_Channel_Reference",
                schema: "dbo",
                table: "Purchases",
                columns: new[] { "AcquisitionChannelCode", "ExternalOrderReference" });

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_ProductAssetId",
                schema: "dbo",
                table: "Purchases",
                column: "ProductAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_PurchaserUserId_PurchasedAt",
                schema: "dbo",
                table: "Purchases",
                columns: new[] { "PurchaserUserId", "PurchasedAt" });

            migrationBuilder.CreateIndex(
                name: "AK_ResaleListing_Asset_Created",
                schema: "dbo",
                table: "ResaleListings",
                columns: new[] { "ProductAssetId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ResaleListings_SellerUserId",
                schema: "dbo",
                table: "ResaleListings",
                column: "SellerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ResaleListings_StatusCode_PublishedAt",
                schema: "dbo",
                table: "ResaleListings",
                columns: new[] { "StatusCode", "PublishedAt" });

            migrationBuilder.CreateIndex(
                name: "AK_Review_Asset_Author",
                schema: "dbo",
                table: "Reviews",
                columns: new[] { "ProductAssetId", "AuthorUserId" },
                unique: true,
                filter: "[ProductAssetId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_AuthorUserId",
                schema: "dbo",
                table: "Reviews",
                column: "AuthorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_ProductId_CreatedAt",
                schema: "dbo",
                table: "Reviews",
                columns: new[] { "ProductId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "AK_RolePermissionAssignment_Open",
                schema: "dbo",
                table: "RolePermissionAssignments",
                columns: new[] { "RoleId", "PermissionId" },
                unique: true,
                filter: "[EndedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissionAssignments_PermissionId",
                schema: "dbo",
                table: "RolePermissionAssignments",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "AK_Role_RoleCode",
                schema: "dbo",
                table: "Roles",
                column: "RoleCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "AK_RuleVersion_Rule_Label",
                schema: "dbo",
                table: "RuleVersions",
                columns: new[] { "ScoringRuleId", "VersionLabel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavedComparisonItems_ProductId",
                schema: "dbo",
                table: "SavedComparisonItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SavedComparisons_UserId_CreatedAt",
                schema: "dbo",
                table: "SavedComparisons",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "AK_ScoringRule_Code",
                schema: "dbo",
                table: "ScoringRules",
                column: "RuleCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionRequirementLinks_EvidenceRequirementId",
                schema: "dbo",
                table: "SubmissionRequirementLinks",
                column: "EvidenceRequirementId");

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_ProductAssetId_RecordedAt",
                schema: "dbo",
                table: "UsageRecords",
                columns: new[] { "ProductAssetId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_RecordedByUserId",
                schema: "dbo",
                table: "UsageRecords",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "AK_UserPreference_Scope",
                schema: "dbo",
                table: "UserPreferences",
                columns: new[] { "UserId", "PreferenceType", "PreferenceScope" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "AK_UserRoleAssignment_Open",
                schema: "dbo",
                table: "UserRoleAssignments",
                columns: new[] { "UserId", "RoleId" },
                unique: true,
                filter: "[EndedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UserRoleAssignments_RoleId",
                schema: "dbo",
                table: "UserRoleAssignments",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "AK_User_ContactEmail",
                schema: "dbo",
                table: "Users",
                column: "ContactEmail",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_AccountStatusCode",
                schema: "dbo",
                table: "Users",
                column: "AccountStatusCode");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationEvidenceLinks_EvidenceSubmissionId",
                schema: "dbo",
                table: "ValidationEvidenceLinks",
                column: "EvidenceSubmissionId");

            migrationBuilder.AddForeignKey(
                name: "FK_EligibilityOwnershipBasis_OwnershipValidations_OwnershipValidationId",
                schema: "dbo",
                table: "EligibilityOwnershipBasis",
                column: "OwnershipValidationId",
                principalSchema: "dbo",
                principalTable: "OwnershipValidations",
                principalColumn: "OwnershipValidationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OwnershipPeriods_OwnershipTransfers_OpeningTransferId",
                schema: "dbo",
                table: "OwnershipPeriods",
                column: "OpeningTransferId",
                principalSchema: "dbo",
                principalTable: "OwnershipTransfers",
                principalColumn: "OwnershipTransferId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_CategoryId",
                schema: "dbo",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_OwnershipPeriods_Users_UserId",
                schema: "dbo",
                table: "OwnershipPeriods");

            migrationBuilder.DropForeignKey(
                name: "FK_OwnershipTransfers_Users_NewOwnerUserId",
                schema: "dbo",
                table: "OwnershipTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_Purchases_Users_PurchaserUserId",
                schema: "dbo",
                table: "Purchases");

            migrationBuilder.DropForeignKey(
                name: "FK_OwnershipPeriods_ProductAssets_ProductAssetId",
                schema: "dbo",
                table: "OwnershipPeriods");

            migrationBuilder.DropForeignKey(
                name: "FK_OwnershipTransfers_ProductAssets_ProductAssetId",
                schema: "dbo",
                table: "OwnershipTransfers");

            migrationBuilder.DropForeignKey(
                name: "FK_Purchases_ProductAssets_ProductAssetId",
                schema: "dbo",
                table: "Purchases");

            migrationBuilder.DropForeignKey(
                name: "FK_OwnershipPeriods_OwnershipTransfers_OpeningTransferId",
                schema: "dbo",
                table: "OwnershipPeriods");

            migrationBuilder.DropTable(
                name: "AttributeAllowedValues",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AuditRecords",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BlockingConditions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CompatibilityConditions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ConditionClaims",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CriterionWeights",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DecisionExplanations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DecisionRequestCandidateAssets",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DecisionRequestCandidateProducts",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DecisionResultItems",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EligibilityConditionBasis",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EligibilityEvidenceBasis",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EligibilityOwnershipBasis",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EvidenceItems",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "FactEvidenceLinks",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InformationConflicts",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ListingStatusEvents",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PriceRecords",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ProductAssetIdentifiers",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ProductVariants",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Reviews",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RolePermissionAssignments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SavedComparisonItems",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SubmissionRequirementLinks",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "UsageRecords",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "UserPreferences",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "UserRoleAssignments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ValidationEvidenceLinks",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CompatibilityRelationships",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DecisionCriteria",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DecisionResults",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ConditionAssessments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EvidenceAssessments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ListingEligibilityAssessments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ProductFacts",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Permissions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SavedComparisons",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EvidenceRequirements",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Roles",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "OwnershipValidations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CompatibilityRules",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DecisionRequests",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "EvidenceSubmissions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AttributeDefinitions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ProductSources",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RuleVersions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ResaleListings",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ScoringRules",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Categories",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ProductAssets",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Products",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "OwnershipTransfers",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "OwnershipPeriods",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Purchases",
                schema: "dbo");
        }
    }
}
