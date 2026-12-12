using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechWise.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase10CartOfferIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ProductOfferId",
                schema: "dbo",
                table: "OrderItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProductOfferId",
                schema: "dbo",
                table: "CartItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_ProductOfferId",
                schema: "dbo",
                table: "CartItems",
                column: "ProductOfferId");

            migrationBuilder.AddForeignKey(
                name: "FK_CartItems_ProductOffers_ProductOfferId",
                schema: "dbo",
                table: "CartItems",
                column: "ProductOfferId",
                principalSchema: "dbo",
                principalTable: "ProductOffers",
                principalColumn: "ProductOfferId",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CartItems_ProductOffers_ProductOfferId",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropIndex(
                name: "IX_CartItems_ProductOfferId",
                schema: "dbo",
                table: "CartItems");

            migrationBuilder.DropColumn(
                name: "ProductOfferId",
                schema: "dbo",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "ProductOfferId",
                schema: "dbo",
                table: "CartItems");
        }
    }
}
