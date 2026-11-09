using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace EngineeringProducts.Api.Migrations;
[DbContext(typeof(PlatformDbContext))]
[Migration("20261110120000_AddDataOpsDeploymentTargets")]
public sealed class AddDataOpsDeploymentTargets : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "deployment_targets", schema: "platform_dataops",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                EnvironmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Provider = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CiProvider = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                OidcIssuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                OidcSubject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                OidcAudience = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                StateBackend = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                StateKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                RequireApproval = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_dataops_deployment_targets", x => x.Id);
                table.ForeignKey("FK_dataops_deployment_targets_tenants_TenantId", x => x.TenantId, "platform_identity", "tenants", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_dataops_deployment_targets_projects_ProjectId", x => x.ProjectId, "platform_workspace", "projects", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_dataops_deployment_targets_environments_EnvironmentId", x => x.EnvironmentId, "platform_workspace", "environments", "Id", onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_dataops_deployment_targets_Provider", "\"Provider\" IN ('azure', 'aws', 'gcp')");
                table.CheckConstraint("CK_dataops_deployment_targets_CiProvider", "\"CiProvider\" IN ('github-actions', 'azure-devops')");
                table.CheckConstraint("CK_dataops_deployment_targets_StateBackend", "\"StateBackend\" IN ('s3', 'azure-blob', 'gcs')");
                table.CheckConstraint("CK_dataops_deployment_targets_Status", "\"Status\" IN ('active', 'disabled')");
            });
        migrationBuilder.CreateIndex("IX_dataops_deployment_targets_TenantId_ProjectId_EnvironmentId_Name",
            "deployment_targets", new[] { "TenantId", "ProjectId", "EnvironmentId", "Name" },
            schema: "platform_dataops", unique: true);
        migrationBuilder.CreateIndex("IX_dataops_deployment_targets_ProjectId_EnvironmentId",
            "deployment_targets", new[] { "ProjectId", "EnvironmentId" }, schema: "platform_dataops");
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("deployment_targets", "platform_dataops");
}
