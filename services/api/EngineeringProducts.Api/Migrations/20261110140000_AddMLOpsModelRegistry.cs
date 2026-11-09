using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261110140000_AddMLOpsModelRegistry")]
public sealed class AddMLOpsModelRegistry : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("platform_mlops");
        migrationBuilder.CreateTable(
            name: "model_versions", schema: "platform_mlops",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                ArtifactId = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Framework = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Task = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ModelFormat = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ArtifactSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                MetadataJson = table.Column<string>(type: "jsonb", nullable: false),
                CreatedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mlops_model_versions", x => x.Id);
                table.CheckConstraint("CK_mlops_model_versions_Version", "\"Version\" > 0");
                table.ForeignKey("FK_mlops_model_versions_tenants_TenantId", x => x.TenantId, principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_mlops_model_versions_projects_ProjectId", x => x.ProjectId, principalSchema: "platform_workspace", principalTable: "projects", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_mlops_model_versions_artifacts_ArtifactId", x => x.ArtifactId, principalSchema: "platform_artifacts", principalTable: "artifacts", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "evaluations", schema: "platform_mlops",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                ModelVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                ReportArtifactId = table.Column<Guid>(type: "uuid", nullable: false),
                DatasetFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Evaluator = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                MetricsJson = table.Column<string>(type: "jsonb", nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CreatedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mlops_evaluations", x => x.Id);
                table.CheckConstraint("CK_mlops_evaluations_Status", "\"Status\" IN ('recorded')");
                table.ForeignKey("FK_mlops_evaluations_tenants_TenantId", x => x.TenantId, "platform_identity", "tenants", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_mlops_evaluations_projects_ProjectId", x => x.ProjectId, "platform_workspace", "projects", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_mlops_evaluations_model_versions_ModelVersionId", x => x.ModelVersionId, principalSchema: "platform_mlops", principalTable: "model_versions", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_mlops_evaluations_artifacts_ReportArtifactId", x => x.ReportArtifactId, "platform_artifacts", "artifacts", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "promotions", schema: "platform_mlops",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                ModelVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                EnvironmentId = table.Column<Guid>(type: "uuid", nullable: false),
                Stage = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                CreatedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mlops_promotions", x => x.Id);
                table.CheckConstraint("CK_mlops_promotions_Stage", "\"Stage\" IN ('development', 'test', 'staging', 'production')");
                table.CheckConstraint("CK_mlops_promotions_Status", "\"Status\" IN ('promoted')");
                table.ForeignKey("FK_mlops_promotions_tenants_TenantId", x => x.TenantId, "platform_identity", "tenants", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_mlops_promotions_projects_ProjectId", x => x.ProjectId, "platform_workspace", "projects", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_mlops_promotions_model_versions_ModelVersionId", x => x.ModelVersionId, "platform_mlops", "model_versions", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_mlops_promotions_environments_EnvironmentId", x => x.EnvironmentId, principalSchema: "platform_workspace", principalTable: "environments", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_mlops_model_versions_TenantId_ProjectId_Slug_Version", "model_versions",
            new[] { "TenantId", "ProjectId", "Slug", "Version" }, schema: "platform_mlops", unique: true);
        migrationBuilder.CreateIndex("IX_mlops_model_versions_ProjectId_Slug_Version", "model_versions",
            new[] { "ProjectId", "Slug", "Version" }, schema: "platform_mlops");
        migrationBuilder.CreateIndex("IX_mlops_model_versions_ArtifactId", "model_versions", "ArtifactId", schema: "platform_mlops");
        migrationBuilder.CreateIndex("IX_mlops_evaluations_TenantId_ModelVersionId_CreatedAtUtc", "evaluations",
            new[] { "TenantId", "ModelVersionId", "CreatedAtUtc" }, schema: "platform_mlops");
        migrationBuilder.CreateIndex("IX_mlops_evaluations_ProjectId", "evaluations", "ProjectId", schema: "platform_mlops");
        migrationBuilder.CreateIndex("IX_mlops_evaluations_ReportArtifactId", "evaluations", "ReportArtifactId", schema: "platform_mlops");
        migrationBuilder.CreateIndex("IX_mlops_promotions_TenantId_ModelVersionId_CreatedAtUtc", "promotions",
            new[] { "TenantId", "ModelVersionId", "CreatedAtUtc" }, schema: "platform_mlops");
        migrationBuilder.CreateIndex("IX_mlops_promotions_ProjectId_EnvironmentId_CreatedAtUtc", "promotions",
            new[] { "ProjectId", "EnvironmentId", "CreatedAtUtc" }, schema: "platform_mlops");
        migrationBuilder.CreateIndex("IX_mlops_promotions_EnvironmentId", "promotions", "EnvironmentId", schema: "platform_mlops");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("promotions", "platform_mlops");
        migrationBuilder.DropTable("evaluations", "platform_mlops");
        migrationBuilder.DropTable("model_versions", "platform_mlops");
    }
}
