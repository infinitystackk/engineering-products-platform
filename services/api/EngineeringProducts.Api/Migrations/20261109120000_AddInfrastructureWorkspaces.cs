using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261109120000_AddInfrastructureWorkspaces")]
public sealed class AddInfrastructureWorkspaces : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("platform_iac");
        migrationBuilder.CreateTable(
            name: "workspaces",
            schema: "platform_iac",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Provider = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Environment = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Region = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                ConfigurationJson = table.Column<string>(type: "jsonb", nullable: false),
                PackageSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CreatedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_workspaces", x => x.Id);
                table.ForeignKey("FK_iac_workspaces_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_iac_workspaces_projects_ProjectId", x => x.ProjectId,
                    principalSchema: "platform_workspace", principalTable: "projects",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_iac_workspaces_Provider", "\"Provider\" IN ('azure', 'aws', 'gcp')");
                table.CheckConstraint("CK_iac_workspaces_Status", "\"Status\" IN ('active', 'archived')");
            });

        migrationBuilder.CreateIndex("IX_iac_workspaces_TenantId_Name_Status", "workspaces",
            new[] { "TenantId", "Name", "Status" }, schema: "platform_iac", unique: true);
        migrationBuilder.CreateIndex("IX_iac_workspaces_ProjectId", "workspaces",
            "ProjectId", schema: "platform_iac");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("workspaces", "platform_iac");
        migrationBuilder.DropSchema("platform_iac");
    }
}
