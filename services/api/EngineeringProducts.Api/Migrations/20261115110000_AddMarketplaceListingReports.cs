using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261115110000_AddMarketplaceListingReports")]
public sealed class AddMarketplaceListingReports : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "listing_reports", schema: "marketplace",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                ReporterSubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Category = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Details = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "pending"),
                ResolutionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                ResolvedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ResolvedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_listing_reports", x => x.Id);
                table.CheckConstraint("CK_marketplace_listing_reports_Category", "\"Category\" IN ('security', 'infringement', 'misleading', 'privacy', 'other')");
                table.CheckConstraint("CK_marketplace_listing_reports_Status", "\"Status\" IN ('pending', 'resolved', 'dismissed')");
                table.ForeignKey(name: "FK_listing_reports_products_ProductId", column: x => x.ProductId,
                    principalSchema: "product_registry", principalTable: "products", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex(name: "IX_listing_reports_ProductId_Status", schema: "marketplace", table: "listing_reports", columns: new[] { "ProductId", "Status" });
        migrationBuilder.CreateIndex(name: "IX_listing_reports_ReporterSubjectId_ProductId", schema: "marketplace", table: "listing_reports", columns: new[] { "ReporterSubjectId", "ProductId" }, unique: true, filter: "\"Status\" = 'pending'");
        migrationBuilder.CreateIndex(name: "IX_listing_reports_ReporterSubjectId_ProductId_CreatedAtUtc", schema: "marketplace", table: "listing_reports", columns: new[] { "ReporterSubjectId", "ProductId", "CreatedAtUtc" });
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "listing_reports", schema: "marketplace");
}
