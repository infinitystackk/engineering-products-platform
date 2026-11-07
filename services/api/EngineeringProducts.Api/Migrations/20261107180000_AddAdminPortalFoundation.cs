using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107180000_AddAdminPortalFoundation")]
public sealed class AddAdminPortalFoundation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsSuspended",
            schema: "platform_identity",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "IsVendor",
            schema: "platform_identity",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "IsVendorSuspended",
            schema: "platform_identity",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.DropCheckConstraint(
            name: "CK_approval_requests_Status",
            schema: "platform_approvals",
            table: "approval_requests");

        migrationBuilder.AddCheckConstraint(
            name: "CK_approval_requests_Status",
            schema: "platform_approvals",
            table: "approval_requests",
            sql: "\"Status\" IN ('pending', 'approved', 'rejected', 'changes-requested')");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_approval_requests_Status",
            schema: "platform_approvals",
            table: "approval_requests");

        migrationBuilder.AddCheckConstraint(
            name: "CK_approval_requests_Status",
            schema: "platform_approvals",
            table: "approval_requests",
            sql: "\"Status\" IN ('pending', 'approved', 'rejected')");

        migrationBuilder.DropColumn(name: "IsVendorSuspended", schema: "platform_identity", table: "users");
        migrationBuilder.DropColumn(name: "IsVendor", schema: "platform_identity", table: "users");
        migrationBuilder.DropColumn(name: "IsSuspended", schema: "platform_identity", table: "users");
    }
}
