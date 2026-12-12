using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechWise.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase2GeneralizeProductTruth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NormalizedValue",
                schema: "dbo",
                table: "ProductFacts",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SupportsCompatibility",
                schema: "dbo",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "SupportsConditionGrading",
                schema: "dbo",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "SupportsEditionOrFormat",
                schema: "dbo",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SupportsExpiryOrShelfLife",
                schema: "dbo",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SupportsSerialEvidence",
                schema: "dbo",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                schema: "dbo",
                table: "AttributeDefinitions",
                type: "datetimeoffset",
                nullable: false,
                defaultValueSql: "SYSDATETIMEOFFSET()");

            migrationBuilder.AddColumn<string>(
                name: "FacetTypeCode",
                schema: "dbo",
                table: "AttributeDefinitions",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<bool>(
                name: "IsRequired",
                schema: "dbo",
                table: "AttributeDefinitions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                schema: "dbo",
                table: "AttributeDefinitions",
                type: "datetimeoffset",
                nullable: false,
                defaultValueSql: "SYSDATETIMEOFFSET()");

            // Capability defaults are declared, not inferred. New columns default to true/false for
            // safety, so existing rows are re-stated explicitly here.
            migrationBuilder.Sql(
                """
                UPDATE dbo.Categories
                SET SupportsCompatibility = CASE
                        WHEN CategoryCode IN ('laptops','smartphones','headphones','monitors','tablets') THEN 1
                        ELSE 0 END,
                    SupportsConditionGrading = CASE
                        WHEN CategoryCode IN ('laptops','smartphones','headphones','monitors','tablets','washing_machines','clothing','furniture') THEN 1
                        ELSE 0 END,
                    SupportsSerialEvidence = CASE
                        WHEN CategoryCode IN ('laptops','smartphones','headphones','monitors','tablets','washing_machines') THEN 1
                        ELSE 0 END,
                    SupportsExpiryOrShelfLife = CASE WHEN CategoryCode = 'beauty' THEN 1 ELSE 0 END,
                    SupportsEditionOrFormat = 0;
                """);

            // Derive the presentation hint from the declared value type. A non-filterable attribute
            // keeps "None" even when its values could be displayed.
            migrationBuilder.Sql(
                """
                UPDATE dbo.AttributeDefinitions
                SET FacetTypeCode = CASE
                    WHEN IsFilterable = 0 THEN 'None'
                    WHEN ValueTypeCode = 'number' THEN 'Range'
                    WHEN ValueTypeCode = 'boolean' THEN 'Toggle'
                    ELSE 'MultiSelect' END;
                """);

            // Backfill the matching key from the recorded value. The display value is untouched.
            migrationBuilder.Sql(
                """
                UPDATE dbo.ProductFacts
                SET NormalizedValue = LOWER(LTRIM(RTRIM(
                        REPLACE(REPLACE(REPLACE(REPLACE(TextValue, CHAR(13), ' '), CHAR(10), ' '), CHAR(9), ' '), '  ', ' '))))
                WHERE NormalizedValue IS NULL
                  AND TextValue IS NOT NULL
                  AND LTRIM(RTRIM(TextValue)) <> '';

                UPDATE dbo.ProductFacts
                SET NormalizedValue = CASE WHEN BooleanValue = 1 THEN 'true' ELSE 'false' END
                WHERE NormalizedValue IS NULL AND BooleanValue IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ProductFact_Attribute_Normalized",
                schema: "dbo",
                table: "ProductFacts",
                columns: new[] { "AttributeDefinitionId", "NormalizedValue" });

            migrationBuilder.CreateIndex(
                name: "IX_AttributeDefinition_Category_Filterable",
                schema: "dbo",
                table: "AttributeDefinitions",
                columns: new[] { "PrimaryCategoryId", "IsFilterable" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductFact_Attribute_Normalized",
                schema: "dbo",
                table: "ProductFacts");

            migrationBuilder.DropIndex(
                name: "IX_AttributeDefinition_Category_Filterable",
                schema: "dbo",
                table: "AttributeDefinitions");

            migrationBuilder.DropColumn(
                name: "NormalizedValue",
                schema: "dbo",
                table: "ProductFacts");

            migrationBuilder.DropColumn(
                name: "SupportsCompatibility",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "SupportsConditionGrading",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "SupportsEditionOrFormat",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "SupportsExpiryOrShelfLife",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "SupportsSerialEvidence",
                schema: "dbo",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                schema: "dbo",
                table: "AttributeDefinitions");

            migrationBuilder.DropColumn(
                name: "FacetTypeCode",
                schema: "dbo",
                table: "AttributeDefinitions");

            migrationBuilder.DropColumn(
                name: "IsRequired",
                schema: "dbo",
                table: "AttributeDefinitions");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                schema: "dbo",
                table: "AttributeDefinitions");
        }
    }
}
