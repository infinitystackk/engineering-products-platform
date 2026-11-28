using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

public sealed partial class AddDevelopmentCommerce : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ArtifactRelativePath",
            schema: "product_registry",
            table: "product_releases",
            type: "character varying(512)",
            maxLength: 512,
            nullable: true);

        migrationBuilder.EnsureSchema(name: "commerce");

        migrationBuilder.CreateTable(
            name: "purchases",
            schema: "commerce",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                ProductReleaseId = table.Column<Guid>(type: "uuid", nullable: false),
                PriceMinorUnits = table.Column<int>(type: "integer", nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                PaymentStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_purchases", x => x.Id);
                table.CheckConstraint("CK_commerce_purchases_currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                table.CheckConstraint("CK_commerce_purchases_price", "\"PriceMinorUnits\" BETWEEN 0 AND 1000000");
                table.ForeignKey(name: "FK_purchases_tenants_TenantId", column: x => x.TenantId, principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey(name: "FK_purchases_users_UserId", column: x => x.UserId, principalSchema: "platform_identity", principalTable: "users", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey(name: "FK_purchases_products_ProductId", column: x => x.ProductId, principalSchema: "product_registry", principalTable: "products", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey(name: "FK_purchases_product_releases_ProductReleaseId", column: x => x.ProductReleaseId, principalSchema: "product_registry", principalTable: "product_releases", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "entitlements",
            schema: "commerce",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                ProductReleaseId = table.Column<Guid>(type: "uuid", nullable: false),
                PurchaseId = table.Column<Guid>(type: "uuid", nullable: false),
                GrantedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevokedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_entitlements", x => x.Id);
                table.ForeignKey(name: "FK_entitlements_tenants_TenantId", column: x => x.TenantId, principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey(name: "FK_entitlements_users_UserId", column: x => x.UserId, principalSchema: "platform_identity", principalTable: "users", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey(name: "FK_entitlements_product_releases_ProductReleaseId", column: x => x.ProductReleaseId, principalSchema: "product_registry", principalTable: "product_releases", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey(name: "FK_entitlements_purchases_PurchaseId", column: x => x.PurchaseId, principalSchema: "commerce", principalTable: "purchases", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_purchases_ProductReleaseId", "purchases", "ProductReleaseId", schema: "commerce");
        migrationBuilder.CreateIndex("IX_purchases_ProductId", "purchases", "ProductId", schema: "commerce");
        migrationBuilder.CreateIndex("IX_purchases_TenantId_UserId_CreatedAtUtc", "purchases", new[] { "TenantId", "UserId", "CreatedAtUtc" }, schema: "commerce");
        migrationBuilder.CreateIndex("IX_purchases_UserId", "purchases", "UserId", schema: "commerce");
        migrationBuilder.CreateIndex("IX_entitlements_PurchaseId", "entitlements", "PurchaseId", schema: "commerce");
        migrationBuilder.CreateIndex("IX_entitlements_ProductReleaseId", "entitlements", "ProductReleaseId", schema: "commerce");
        migrationBuilder.CreateIndex("IX_entitlements_TenantId_UserId_ProductReleaseId", "entitlements", new[] { "TenantId", "UserId", "ProductReleaseId" }, schema: "commerce", unique: true);
        migrationBuilder.CreateIndex("IX_entitlements_TenantId_UserId_RevokedAtUtc_ExpiresAtUtc", "entitlements", new[] { "TenantId", "UserId", "RevokedAtUtc", "ExpiresAtUtc" }, schema: "commerce");
        migrationBuilder.CreateIndex("IX_entitlements_UserId", "entitlements", "UserId", schema: "commerce");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "entitlements", schema: "commerce");
        migrationBuilder.DropTable(name: "purchases", schema: "commerce");
        migrationBuilder.DropColumn(name: "ArtifactRelativePath", schema: "product_registry", table: "product_releases");
        migrationBuilder.DropSchema(name: "commerce");
    }
}
