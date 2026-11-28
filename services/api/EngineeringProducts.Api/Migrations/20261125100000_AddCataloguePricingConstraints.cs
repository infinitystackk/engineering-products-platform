using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261125100000_AddCataloguePricingConstraints")]
public sealed class AddCataloguePricingConstraints : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddCheckConstraint(
            name: "CK_listings_PriceMinorUnits_Range",
            schema: "catalogue",
            table: "listings",
            sql: "\"PriceMinorUnits\" BETWEEN 0 AND 1000000");
        migrationBuilder.AddCheckConstraint(
            name: "CK_listings_Currency_Code",
            schema: "catalogue",
            table: "listings",
            sql: "\"Currency\" ~ '^[A-Z]{3}$'");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name: "CK_listings_Currency_Code", schema: "catalogue", table: "listings");
        migrationBuilder.DropCheckConstraint(name: "CK_listings_PriceMinorUnits_Range", schema: "catalogue", table: "listings");
    }
}
