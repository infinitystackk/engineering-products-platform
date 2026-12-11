using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261211120000_AddExternalOidcIdentity")]
/// <inheritdoc />
public partial class AddExternalOidcIdentity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ExternalIssuer",
            schema: "platform_identity",
            table: "users",
            type: "character varying(512)",
            maxLength: 512,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ExternalSubject",
            schema: "platform_identity",
            table: "users",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_users_ExternalIssuer_ExternalSubject",
            schema: "platform_identity",
            table: "users",
            columns: new[] { "ExternalIssuer", "ExternalSubject" },
            unique: true,
            filter: "\"ExternalIssuer\" IS NOT NULL AND \"ExternalSubject\" IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_users_ExternalIssuer_ExternalSubject",
            schema: "platform_identity",
            table: "users");

        migrationBuilder.DropColumn(name: "ExternalIssuer", schema: "platform_identity", table: "users");
        migrationBuilder.DropColumn(name: "ExternalSubject", schema: "platform_identity", table: "users");
    }
}
