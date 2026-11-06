using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261106180000_AddCatalogueAndProductRegistry")]
public sealed class AddCatalogueAndProductRegistry : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "products",
            schema: "product_registry",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_products", x => x.Id));

        migrationBuilder.CreateTable(
            name: "listings",
            schema: "catalogue",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                Category = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_listings", x => x.Id));

        migrationBuilder.CreateTable(
            name: "product_releases",
            schema: "product_registry",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                ManifestJson = table.Column<string>(type: "jsonb", nullable: false),
                ArtifactSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                PublishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_product_releases", x => x.Id);
                table.ForeignKey(
                    name: "FK_product_releases_products_ProductId",
                    column: x => x.ProductId,
                    principalSchema: "product_registry",
                    principalTable: "products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_products_Slug",
            schema: "product_registry",
            table: "products",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_listings_IsPublished_Category_SortOrder",
            schema: "catalogue",
            table: "listings",
            columns: new[] { "IsPublished", "Category", "SortOrder" });

        migrationBuilder.CreateIndex(
            name: "IX_listings_ProductId",
            schema: "catalogue",
            table: "listings",
            column: "ProductId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_product_releases_ProductId_Version",
            schema: "product_registry",
            table: "product_releases",
            columns: new[] { "ProductId", "Version" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "listings", schema: "catalogue");
        migrationBuilder.DropTable(name: "product_releases", schema: "product_registry");
        migrationBuilder.DropTable(name: "products", schema: "product_registry");
    }
}
