using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107100000_AddProductPublishingWorkflow")]
public sealed class AddProductPublishingWorkflow : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "LifecycleStatus",
            schema: "product_registry",
            table: "products",
            type: "character varying(24)",
            maxLength: 24,
            nullable: false,
            defaultValue: "published");

        migrationBuilder.AddColumn<string>(
            name: "OwnerSubjectId",
            schema: "product_registry",
            table: "products",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "ArtifactBytes",
            schema: "product_registry",
            table: "product_releases",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<string>(
            name: "ArtifactStorageKey",
            schema: "product_registry",
            table: "product_releases",
            type: "character varying(240)",
            maxLength: 240,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PublishedBySubjectId",
            schema: "product_registry",
            table: "product_releases",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ValidationEvidenceJson",
            schema: "product_registry",
            table: "product_releases",
            type: "jsonb",
            nullable: false,
            defaultValueSql: "'[]'::jsonb");

        migrationBuilder.AddCheckConstraint(
            name: "CK_products_LifecycleStatus",
            table: "products",
            sql: "\"LifecycleStatus\" IN ('draft', 'published')",
            schema: "product_registry");

        migrationBuilder.AddCheckConstraint(
            name: "CK_product_releases_Status",
            table: "product_releases",
            sql: "\"Status\" IN ('quarantined', 'validated', 'rejected', 'published')",
            schema: "product_registry");

        migrationBuilder.AddCheckConstraint(
            name: "CK_product_releases_ArtifactBytes",
            table: "product_releases",
            sql: "\"ArtifactBytes\" >= 0",
            schema: "product_registry");

        migrationBuilder.CreateIndex(
            name: "IX_products_OwnerSubjectId",
            schema: "product_registry",
            table: "products",
            column: "OwnerSubjectId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_product_releases_ArtifactBytes", "product_releases", "product_registry");
        migrationBuilder.DropCheckConstraint("CK_product_releases_Status", "product_releases", "product_registry");
        migrationBuilder.DropCheckConstraint("CK_products_LifecycleStatus", "products", "product_registry");
        migrationBuilder.DropIndex("IX_products_OwnerSubjectId", "product_registry", "products");
        migrationBuilder.DropColumn("LifecycleStatus", "product_registry", "products");
        migrationBuilder.DropColumn("OwnerSubjectId", "product_registry", "products");
        migrationBuilder.DropColumn("ArtifactBytes", "product_registry", "product_releases");
        migrationBuilder.DropColumn("ArtifactStorageKey", "product_registry", "product_releases");
        migrationBuilder.DropColumn("PublishedBySubjectId", "product_registry", "product_releases");
        migrationBuilder.DropColumn("ValidationEvidenceJson", "product_registry", "product_releases");
    }
}
