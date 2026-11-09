using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace EngineeringProducts.Api.Migrations;
[DbContext(typeof(PlatformDbContext))]
[Migration("20261110100000_AddDataOpsPipelineVersions")]
public sealed class AddDataOpsPipelineVersions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "pipeline_versions", schema: "platform_dataops",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Provider = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PipelineType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                DefinitionJson = table.Column<string>(type: "jsonb", nullable: false),
                DefinitionSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ValidationStatus = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                CreatedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_pipeline_versions", x => x.Id);
                table.ForeignKey("FK_dataops_pipeline_versions_tenants_TenantId", x => x.TenantId, principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_dataops_pipeline_versions_projects_ProjectId", x => x.ProjectId, principalSchema: "platform_workspace", principalTable: "projects", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_dataops_pipeline_versions_Provider", "\"Provider\" IN ('azure', 'aws', 'gcp')");
                table.CheckConstraint("CK_dataops_pipeline_versions_PipelineType", "\"PipelineType\" IN ('batch')");
                table.CheckConstraint("CK_dataops_pipeline_versions_Version", "\"Version\" > 0");
                table.CheckConstraint("CK_dataops_pipeline_versions_ValidationStatus", "\"ValidationStatus\" IN ('validated')");
            });
        migrationBuilder.CreateIndex("IX_pipeline_versions_TenantId_ProjectId_Slug_Version", "pipeline_versions",
            new[] { "TenantId", "ProjectId", "Slug", "Version" }, schema: "platform_dataops", unique: true);
        migrationBuilder.CreateIndex("IX_pipeline_versions_ProjectId_Slug_Version", "pipeline_versions",
            new[] { "ProjectId", "Slug", "Version" }, schema: "platform_dataops");
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("pipeline_versions", "platform_dataops");
}
