using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107190000_ProductCatalogueVendorListings")]
public sealed class ProductCatalogueVendorListings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "ListingType", schema: "catalogue", table: "listings", type: "character varying(24)", maxLength: 24, nullable: false, defaultValue: "official");
        migrationBuilder.AddColumn<string>(name: "SubmissionStatus", schema: "catalogue", table: "listings", type: "character varying(24)", maxLength: 24, nullable: false, defaultValue: "approved");
        migrationBuilder.AddColumn<string>(name: "VendorSubjectId", schema: "catalogue", table: "listings", type: "character varying(200)", maxLength: 200, nullable: true);
        migrationBuilder.AddColumn<string>(name: "TagsJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "ScreenshotsJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "DocumentationUrlsJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "SupportedPlatformsJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "DependenciesJson", schema: "catalogue", table: "listings", type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb");
        migrationBuilder.AddColumn<string>(name: "PricingModel", schema: "catalogue", table: "listings", type: "character varying(24)", maxLength: 24, nullable: false, defaultValue: "free");
        migrationBuilder.AddColumn<decimal>(name: "PriceAmount", schema: "catalogue", table: "listings", type: "numeric(12,2)", precision: 12, scale: 2, nullable: true);
        migrationBuilder.AddColumn<string>(name: "Currency", schema: "catalogue", table: "listings", type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "USD");
        migrationBuilder.AddColumn<string>(name: "LicenseName", schema: "catalogue", table: "listings", type: "character varying(120)", maxLength: 120, nullable: false, defaultValue: "Not specified");
        migrationBuilder.AddColumn<string>(name: "LicenseTermsUrl", schema: "catalogue", table: "listings", type: "character varying(2000)", maxLength: 2000, nullable: true);
        migrationBuilder.AddColumn<string>(name: "ReleaseNotes", schema: "catalogue", table: "listings", type: "character varying(4000)", maxLength: 4000, nullable: false, defaultValue: "");

        migrationBuilder.AddCheckConstraint(name: "CK_catalogue_listings_ListingType", schema: "catalogue", table: "listings", sql: "\"ListingType\" IN ('official', 'third-party')");
        migrationBuilder.AddCheckConstraint(name: "CK_catalogue_listings_SubmissionStatus", schema: "catalogue", table: "listings", sql: "\"SubmissionStatus\" IN ('draft', 'pending', 'approved', 'rejected', 'changes-requested')");
        migrationBuilder.AddCheckConstraint(name: "CK_catalogue_listings_PricingModel", schema: "catalogue", table: "listings", sql: "\"PricingModel\" IN ('free', 'one-time', 'subscription', 'quote')");
        migrationBuilder.AddCheckConstraint(name: "CK_catalogue_listings_PriceAmount", schema: "catalogue", table: "listings", sql: "\"PriceAmount\" IS NULL OR \"PriceAmount\" >= 0");
        migrationBuilder.AddCheckConstraint(name: "CK_catalogue_listings_PublicApproval", schema: "catalogue", table: "listings", sql: "NOT \"IsPublished\" OR \"SubmissionStatus\" = 'approved'");

        migrationBuilder.CreateTable(
            name: "vendor_profiles",
            schema: "catalogue",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                VendorSubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Slug = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                BusinessName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                Website = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                IsPublic = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_vendor_profiles", x => x.Id));

        migrationBuilder.CreateIndex(name: "IX_vendor_profiles_VendorSubjectId", schema: "catalogue", table: "vendor_profiles", column: "VendorSubjectId", unique: true);
        migrationBuilder.CreateIndex(name: "IX_vendor_profiles_Slug", schema: "catalogue", table: "vendor_profiles", column: "Slug", unique: true);
        migrationBuilder.CreateIndex(name: "IX_vendor_profiles_IsPublic_Slug", schema: "catalogue", table: "vendor_profiles", columns: new[] { "IsPublic", "Slug" });
        migrationBuilder.CreateIndex(name: "IX_listings_ListingType_SubmissionStatus_VendorSubjectId", schema: "catalogue", table: "listings", columns: new[] { "ListingType", "SubmissionStatus", "VendorSubjectId" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "vendor_profiles", schema: "catalogue");
        migrationBuilder.DropIndex(name: "IX_listings_ListingType_SubmissionStatus_VendorSubjectId", schema: "catalogue", table: "listings");
        migrationBuilder.DropCheckConstraint(name: "CK_catalogue_listings_PublicApproval", schema: "catalogue", table: "listings");
        migrationBuilder.DropCheckConstraint(name: "CK_catalogue_listings_PriceAmount", schema: "catalogue", table: "listings");
        migrationBuilder.DropCheckConstraint(name: "CK_catalogue_listings_PricingModel", schema: "catalogue", table: "listings");
        migrationBuilder.DropCheckConstraint(name: "CK_catalogue_listings_SubmissionStatus", schema: "catalogue", table: "listings");
        migrationBuilder.DropCheckConstraint(name: "CK_catalogue_listings_ListingType", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "ReleaseNotes", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "LicenseTermsUrl", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "LicenseName", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "Currency", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "PriceAmount", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "PricingModel", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "DependenciesJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "SupportedPlatformsJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "DocumentationUrlsJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "ScreenshotsJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "TagsJson", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "VendorSubjectId", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "SubmissionStatus", schema: "catalogue", table: "listings");
        migrationBuilder.DropColumn(name: "ListingType", schema: "catalogue", table: "listings");
    }
}
