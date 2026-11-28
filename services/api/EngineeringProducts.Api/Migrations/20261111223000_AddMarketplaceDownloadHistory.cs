using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261111223000_AddMarketplaceDownloadHistory")]
public sealed class AddMarketplaceDownloadHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "download_audits",
            schema: "marketplace",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BuyerSubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ProductReleaseId = table.Column<Guid>(type: "uuid", nullable: false),
                Outcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_download_audits", x => x.Id);
                table.CheckConstraint("CK_marketplace_download_audits_Outcome", "\"Outcome\" IN ('succeeded', 'denied')");
                table.ForeignKey(
                    name: "FK_download_audits_product_releases_ProductReleaseId",
                    column: x => x.ProductReleaseId,
                    principalSchema: "product_registry",
                    principalTable: "product_releases",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(name: "IX_download_audits_BuyerSubjectId_OccurredAtUtc", schema: "marketplace", table: "download_audits", columns: new[] { "BuyerSubjectId", "OccurredAtUtc" });
        migrationBuilder.CreateIndex(name: "IX_download_audits_ProductReleaseId", schema: "marketplace", table: "download_audits", column: "ProductReleaseId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "download_audits", schema: "marketplace");
    }
}
