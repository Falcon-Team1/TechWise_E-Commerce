using System;

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechWise.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderPaymentLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_UserId",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress",
                schema: "dbo",
                table: "Orders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                schema: "dbo",
                table: "Orders",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethodCode",
                schema: "dbo",
                table: "Orders",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "ResaleListingId",
                schema: "dbo",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE [dbo].[Orders] SET [PaymentMethodCode] = 'Online' WHERE [PaymentMethodCode] = ''");

            migrationBuilder.CreateIndex(
                name: "UQ_PaymentAttempt_ProviderReference",
                schema: "dbo",
                table: "PaymentAttempts",
                column: "ProviderReference",
                unique: true,
                filter: "[ProviderReference] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Order_ResaleListing",
                schema: "dbo",
                table: "Orders",
                column: "ResaleListingId");

            migrationBuilder.CreateIndex(
                name: "UQ_Order_User_IdempotencyKey",
                schema: "dbo",
                table: "Orders",
                columns: new[] { "UserId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_PaymentAttempt_ProviderReference",
                schema: "dbo",
                table: "PaymentAttempts");

            migrationBuilder.DropIndex(
                name: "IX_Order_ResaleListing",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "UQ_Order_User_IdempotencyKey",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentMethodCode",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ResaleListingId",
                schema: "dbo",
                table: "Orders");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_UserId",
                schema: "dbo",
                table: "Orders",
                column: "UserId");
        }
    }
}
