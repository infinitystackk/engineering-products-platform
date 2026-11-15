using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261115100000_AllowRevokedProductReleases")]
public sealed class AllowRevokedProductReleases : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_product_releases_Status",
            schema: "product_registry",
            table: "product_releases");
        migrationBuilder.AddCheckConstraint(
            name: "CK_product_releases_Status",
            schema: "product_registry",
            table: "product_releases",
            sql: "\"Status\" IN ('quarantined', 'validated', 'rejected', 'published', 'revoked')");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE product_registry.product_releases SET \"Status\" = 'rejected' WHERE \"Status\" = 'revoked';");
        migrationBuilder.DropCheckConstraint(
            name: "CK_product_releases_Status",
            schema: "product_registry",
            table: "product_releases");
        migrationBuilder.AddCheckConstraint(
            name: "CK_product_releases_Status",
            schema: "product_registry",
            table: "product_releases",
            sql: "\"Status\" IN ('quarantined', 'validated', 'rejected', 'published')");
    }
}
