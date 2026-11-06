using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107100000_AddPlatformIdentity")]
public sealed class AddPlatformIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "platform_identity");

        migrationBuilder.CreateTable(
            name: "tenants",
            schema: "platform_identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_tenants", x => x.Id));

        migrationBuilder.CreateTable(
            name: "users",
            schema: "platform_identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                NormalizedEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                DisplayName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                PasswordHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                TenantRole = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_users", x => x.Id);
                table.ForeignKey(
                    name: "FK_users_tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "platform_identity",
                    principalTable: "tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "audit_events",
            schema: "platform_identity",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Target = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                Outcome = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_audit_events", x => x.Id));

        migrationBuilder.CreateIndex(name: "IX_tenants_Slug", schema: "platform_identity", table: "tenants", column: "Slug", unique: true);
        migrationBuilder.CreateIndex(name: "IX_users_NormalizedEmail", schema: "platform_identity", table: "users", column: "NormalizedEmail", unique: true);
        migrationBuilder.CreateIndex(name: "IX_users_TenantId", schema: "platform_identity", table: "users", column: "TenantId");
        migrationBuilder.CreateIndex(name: "IX_audit_events_ActorUserId_CreatedAtUtc", schema: "platform_identity", table: "audit_events", columns: ["ActorUserId", "CreatedAtUtc"]);
        migrationBuilder.CreateIndex(name: "IX_audit_events_TenantId_CreatedAtUtc", schema: "platform_identity", table: "audit_events", columns: ["TenantId", "CreatedAtUtc"]);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "audit_events", schema: "platform_identity");
        migrationBuilder.DropTable(name: "users", schema: "platform_identity");
        migrationBuilder.DropTable(name: "tenants", schema: "platform_identity");
        migrationBuilder.DropSchema(name: "platform_identity");
    }
}
