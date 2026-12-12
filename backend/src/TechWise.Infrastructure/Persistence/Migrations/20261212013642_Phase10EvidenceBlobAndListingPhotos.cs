using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechWise.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase10EvidenceBlobAndListingPhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "OriginalSizeBytes",
                schema: "dbo",
                table: "EvidenceItems",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EvidenceBlobs",
                schema: "dbo",
                columns: table => new
                {
                    EvidenceBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    OriginalSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvidenceBlobs", x => x.EvidenceBlobId);
                });

            migrationBuilder.CreateTable(
                name: "ListingPhotos",
                schema: "dbo",
                columns: table => new
                {
                    ListingPhotoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResaleListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    OriginalSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    PixelWidth = table.Column<int>(type: "int", nullable: false),
                    PixelHeight = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingPhotos", x => x.ListingPhotoId);
                    table.ForeignKey(
                        name: "FK_ListingPhotos_ResaleListings_ResaleListingId",
                        column: x => x.ResaleListingId,
                        principalSchema: "dbo",
                        principalTable: "ResaleListings",
                        principalColumn: "ResaleListingId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "AK_EvidenceBlob_StorageReference",
                schema: "dbo",
                table: "EvidenceBlobs",
                column: "StorageReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ListingPhotos_ResaleListingId_DisplayOrder",
                schema: "dbo",
                table: "ListingPhotos",
                columns: new[] { "ResaleListingId", "DisplayOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EvidenceBlobs",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ListingPhotos",
                schema: "dbo");

            migrationBuilder.DropColumn(
                name: "OriginalSizeBytes",
                schema: "dbo",
                table: "EvidenceItems");
        }
    }
}
