using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261125170000_AddProductReviewDecisions")]
public sealed partial class AddProductReviewDecisions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "product_review_decisions",
            schema: "product_registry",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProductReleaseId = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Action = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_product_review_decisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_product_review_decisions_product_releases_ProductReleaseId",
                    column: x => x.ProductReleaseId,
                    principalSchema: "product_registry",
                    principalTable: "product_releases",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_product_review_decisions_users_ReviewerUserId",
                    column: x => x.ReviewerUserId,
                    principalSchema: "platform_identity",
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_product_review_decisions_ProductReleaseId_CreatedAtUtc",
            schema: "product_registry",
            table: "product_review_decisions",
            columns: new[] { "ProductReleaseId", "CreatedAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_product_review_decisions_ReviewerUserId_CreatedAtUtc",
            schema: "product_registry",
            table: "product_review_decisions",
            columns: new[] { "ReviewerUserId", "CreatedAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "product_review_decisions", schema: "product_registry");
}
