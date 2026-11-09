using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261110150000_AddMarketplaceEntitlements")]
public sealed class AddMarketplaceEntitlements : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("marketplace");
        migrationBuilder.CreateTable(
            name: "entitlements",
            schema: "marketplace",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BuyerSubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ProductReleaseId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                AcquiredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                RevocationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_entitlements", x => x.Id);
                table.CheckConstraint("CK_marketplace_entitlements_Status", "\"Status\" IN ('active', 'revoked')");
                table.ForeignKey(
                    name: "FK_entitlements_product_releases_ProductReleaseId",
                    column: x => x.ProductReleaseId,
                    principalSchema: "product_registry",
                    principalTable: "product_releases",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_entitlements_BuyerSubjectId_ProductReleaseId",
            schema: "marketplace",
            table: "entitlements",
            columns: new[] { "BuyerSubjectId", "ProductReleaseId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_entitlements_ProductReleaseId",
            schema: "marketplace",
            table: "entitlements",
            column: "ProductReleaseId");

        migrationBuilder.CreateIndex(
            name: "IX_entitlements_BuyerSubjectId_AcquiredAtUtc",
            schema: "marketplace",
            table: "entitlements",
            columns: new[] { "BuyerSubjectId", "AcquiredAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "entitlements", schema: "marketplace");
    }
}
