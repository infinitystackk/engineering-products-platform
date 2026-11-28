using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261125180000_AddProductOwnership")]
public sealed partial class AddProductOwnership : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "OwnerTenantId", schema: "product_registry", table: "products", type: "uuid", nullable: true);
        migrationBuilder.AddColumn<Guid>(
            name: "OwnerUserId", schema: "product_registry", table: "products", type: "uuid", nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_products_OwnerAssociation", schema: "product_registry", table: "products",
            sql: "(\"OwnerTenantId\" IS NULL AND \"OwnerUserId\" IS NULL) OR (\"OwnerTenantId\" IS NOT NULL AND \"OwnerUserId\" IS NOT NULL)");

        migrationBuilder.CreateIndex(
            name: "IX_products_OwnerTenantId", schema: "product_registry", table: "products",
            column: "OwnerTenantId", filter: "\"OwnerTenantId\" IS NOT NULL");
        migrationBuilder.CreateIndex(
            name: "IX_products_OwnerUserId", schema: "product_registry", table: "products",
            column: "OwnerUserId");

        migrationBuilder.AddForeignKey(
            name: "FK_products_tenants_OwnerTenantId", schema: "product_registry", table: "products",
            column: "OwnerTenantId", principalSchema: "platform_identity", principalTable: "tenants",
            principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddForeignKey(
            name: "FK_products_users_OwnerUserId", schema: "product_registry", table: "products",
            column: "OwnerUserId", principalSchema: "platform_identity", principalTable: "users",
            principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_products_tenants_OwnerTenantId", "products", "product_registry");
        migrationBuilder.DropForeignKey("FK_products_users_OwnerUserId", "products", "product_registry");
        migrationBuilder.DropCheckConstraint("CK_products_OwnerAssociation", "products", "product_registry");
        migrationBuilder.DropIndex("IX_products_OwnerTenantId", "products", "product_registry");
        migrationBuilder.DropColumn("OwnerTenantId", "products", "product_registry");
        migrationBuilder.DropColumn("OwnerUserId", "products", "product_registry");
    }
}
