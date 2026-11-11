using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261111220000_AddMarketplaceListingQualityMetadata")]
public sealed class AddMarketplaceListingQualityMetadata : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "PrerequisitesJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "CompatibilityJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "EvidenceUrlsJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "RequiredPermissionsJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "ThirdPartyDependenciesJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "DeliverablesJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "ExclusionsJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "SupportPolicy", schema: "catalogue", table: "listings", type: "character varying(2000)", maxLength: 2000, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<string>(name: "TestScope", schema: "catalogue", table: "listings", type: "character varying(2000)", maxLength: 2000, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<string>(name: "RequiredCosts", schema: "catalogue", table: "listings", type: "character varying(2000)", maxLength: 2000, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<string>(name: "RollbackSteps", schema: "catalogue", table: "listings", type: "character varying(4000)", maxLength: 4000, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<bool>(name: "SellerRightsConfirmed", schema: "catalogue", table: "listings", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<bool>(name: "ContentSafetyConfirmed", schema: "catalogue", table: "listings", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<string>(name: "RiskClassification", schema: "catalogue", table: "listings", type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "PrerequisitesJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "CompatibilityJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "EvidenceUrlsJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "RequiredPermissionsJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "ThirdPartyDependenciesJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "DeliverablesJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "ExclusionsJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "SupportPolicy", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "TestScope", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "RequiredCosts", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "RollbackSteps", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "SellerRightsConfirmed", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "ContentSafetyConfirmed", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "RiskClassification", schema: "catalogue", table: "listings");
    }
}
