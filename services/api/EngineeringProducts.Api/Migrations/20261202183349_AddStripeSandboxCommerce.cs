using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddStripeSandboxCommerce : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SandboxCheckoutId",
                schema: "commerce",
                table: "purchases",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SandboxPaymentIntentId",
                schema: "commerce",
                table: "purchases",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SandboxRefundId",
                schema: "commerce",
                table: "purchases",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SandboxListingFeeMinorUnits",
                schema: "commerce",
                table: "purchases",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SandboxPlatformFeeMinorUnits",
                schema: "commerce",
                table: "purchases",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "sandbox_fee_entries",
                schema: "commerce",
                columns: table => new
                {
                    PurchaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AmountMinorUnits = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sandbox_fee_entries", x => new { x.PurchaseId, x.Kind });
                    table.ForeignKey(
                        name: "FK_sandbox_fee_entries_purchases_PurchaseId",
                        column: x => x.PurchaseId,
                        principalSchema: "commerce",
                        principalTable: "purchases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sandbox_webhook_receipts",
                schema: "commerce",
                columns: table => new
                {
                    EventId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    PurchaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sandbox_webhook_receipts", x => x.EventId);
                    table.ForeignKey(
                        name: "FK_sandbox_webhook_receipts_purchases_PurchaseId",
                        column: x => x.PurchaseId,
                        principalSchema: "commerce",
                        principalTable: "purchases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_purchases_SandboxCheckoutId",
                schema: "commerce",
                table: "purchases",
                column: "SandboxCheckoutId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchases_SandboxPaymentIntentId",
                schema: "commerce",
                table: "purchases",
                column: "SandboxPaymentIntentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchases_SandboxRefundId",
                schema: "commerce",
                table: "purchases",
                column: "SandboxRefundId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_purchases_TenantId_UserId_ProductReleaseId",
                schema: "commerce",
                table: "purchases",
                columns: new[] { "TenantId", "UserId", "ProductReleaseId" },
                unique: true,
                filter: "\"PaymentStatus\" IN ('sandbox-pending', 'sandbox-completed', 'sandbox-refund-pending')");

            migrationBuilder.CreateIndex(
                name: "IX_sandbox_webhook_receipts_PurchaseId",
                schema: "commerce",
                table: "sandbox_webhook_receipts",
                column: "PurchaseId");

            migrationBuilder.Sql("""
                CREATE FUNCTION commerce.reject_sandbox_ledger_mutation() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Sandbox fee entries and webhook receipts are append-only';
                END;
                $$;
                CREATE TRIGGER sandbox_fee_entries_append_only
                    BEFORE UPDATE OR DELETE OR TRUNCATE ON commerce.sandbox_fee_entries
                    FOR EACH STATEMENT EXECUTE FUNCTION commerce.reject_sandbox_ledger_mutation();
                CREATE TRIGGER sandbox_webhook_receipts_append_only
                    BEFORE UPDATE OR DELETE OR TRUNCATE ON commerce.sandbox_webhook_receipts
                    FOR EACH STATEMENT EXECUTE FUNCTION commerce.reject_sandbox_ledger_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sandbox_fee_entries",
                schema: "commerce");

            migrationBuilder.DropTable(
                name: "sandbox_webhook_receipts",
                schema: "commerce");

            migrationBuilder.Sql("DROP FUNCTION commerce.reject_sandbox_ledger_mutation();");

            migrationBuilder.DropIndex(
                name: "IX_purchases_SandboxCheckoutId",
                schema: "commerce",
                table: "purchases");

            migrationBuilder.DropIndex(
                name: "IX_purchases_SandboxPaymentIntentId",
                schema: "commerce",
                table: "purchases");

            migrationBuilder.DropIndex(
                name: "IX_purchases_SandboxRefundId",
                schema: "commerce",
                table: "purchases");

            migrationBuilder.DropIndex(
                name: "IX_purchases_TenantId_UserId_ProductReleaseId",
                schema: "commerce",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "SandboxPlatformFeeMinorUnits",
                schema: "commerce",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "SandboxListingFeeMinorUnits",
                schema: "commerce",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "SandboxCheckoutId",
                schema: "commerce",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "SandboxPaymentIntentId",
                schema: "commerce",
                table: "purchases");

            migrationBuilder.DropColumn(
                name: "SandboxRefundId",
                schema: "commerce",
                table: "purchases");
        }
    }
}
