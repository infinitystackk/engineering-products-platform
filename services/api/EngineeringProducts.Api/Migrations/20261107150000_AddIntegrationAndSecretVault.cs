using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107150000_AddIntegrationAndSecretVault")]
public sealed class AddIntegrationAndSecretVault : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("platform_secrets");
        migrationBuilder.EnsureSchema("platform_integrations");

        migrationBuilder.CreateTable(
            name: "secrets",
            schema: "platform_secrets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Ciphertext = table.Column<string>(type: "text", nullable: false),
                Nonce = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                AuthenticationTag = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                KeyVersion = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_secrets", x => x.Id);
                table.ForeignKey(
                    name: "FK_secrets_tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "platform_identity",
                    principalTable: "tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "integrations",
            schema: "platform_integrations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                CredentialSecretId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ConfigurationJson = table.Column<string>(type: "jsonb", nullable: false),
                Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_integrations", x => x.Id);
                table.ForeignKey(
                    name: "FK_integrations_secrets_CredentialSecretId",
                    column: x => x.CredentialSecretId,
                    principalSchema: "platform_secrets",
                    principalTable: "secrets",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_integrations_tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "platform_identity",
                    principalTable: "tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_secrets_TenantId_Name",
            schema: "platform_secrets",
            table: "secrets",
            columns: new[] { "TenantId", "Name" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_integrations_TenantId_Provider_Name",
            schema: "platform_integrations",
            table: "integrations",
            columns: new[] { "TenantId", "Provider", "Name" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_integrations_CredentialSecretId",
            schema: "platform_integrations",
            table: "integrations",
            column: "CredentialSecretId");
        migrationBuilder.AddCheckConstraint(
            name: "CK_integrations_Status",
            schema: "platform_integrations",
            table: "integrations",
            sql: "\"Status\" IN ('configured', 'disabled')");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "integrations", schema: "platform_integrations");
        migrationBuilder.DropTable(name: "secrets", schema: "platform_secrets");
        migrationBuilder.DropSchema("platform_integrations");
        migrationBuilder.DropSchema("platform_secrets");
    }
}