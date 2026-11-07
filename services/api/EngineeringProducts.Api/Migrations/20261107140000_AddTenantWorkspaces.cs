using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107140000_AddTenantWorkspaces")]
public sealed class AddTenantWorkspaces : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "platform_workspace");

        migrationBuilder.CreateTable(
            name: "projects",
            schema: "platform_workspace",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_projects", x => x.Id);
                table.ForeignKey(
                    name: "FK_projects_tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "platform_identity",
                    principalTable: "tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "environments",
            schema: "platform_workspace",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Tier = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_environments", x => x.Id);
                table.ForeignKey(
                    name: "FK_environments_projects_ProjectId",
                    column: x => x.ProjectId,
                    principalSchema: "platform_workspace",
                    principalTable: "projects",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(name: "IX_projects_TenantId_Slug", schema: "platform_workspace", table: "projects", columns: new[] { "TenantId", "Slug" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_projects_TenantId_Status_Name", schema: "platform_workspace", table: "projects", columns: new[] { "TenantId", "Status", "Name" });
        migrationBuilder.CreateIndex(name: "IX_environments_ProjectId_Slug", schema: "platform_workspace", table: "environments", columns: new[] { "ProjectId", "Slug" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_environments_ProjectId_Status_Tier", schema: "platform_workspace", table: "environments", columns: new[] { "ProjectId", "Status", "Tier" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "environments", schema: "platform_workspace");
        migrationBuilder.DropTable(name: "projects", schema: "platform_workspace");
        migrationBuilder.DropSchema(name: "platform_workspace");
    }
}
