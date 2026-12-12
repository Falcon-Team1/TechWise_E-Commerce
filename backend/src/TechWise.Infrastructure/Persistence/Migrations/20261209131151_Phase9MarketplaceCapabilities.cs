using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechWise.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase9MarketplaceCapabilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SealConditionCode",
                schema: "dbo",
                table: "ResaleListings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "NotApplicable");

            migrationBuilder.AddColumn<bool>(
                name: "SupportsResale",
                schema: "dbo",
                table: "Categories",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SealConditionCode",
                schema: "dbo",
                table: "ResaleListings");

            migrationBuilder.DropColumn(
                name: "SupportsResale",
                schema: "dbo",
                table: "Categories");
        }
    }
}
