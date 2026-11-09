using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace EngineeringProducts.Api.Migrations;
[DbContext(typeof(PlatformDbContext))]
[Migration("20261110130000_AddDataOpsPipelineRuns")]
public sealed class AddDataOpsPipelineRuns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "pipeline_runs", schema: "platform_dataops",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                PipelineVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                EnvironmentId = table.Column<Guid>(type: "uuid", nullable: false),
                IdempotencyKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                RowsRead = table.Column<long>(type: "bigint", nullable: false),
                RowsWritten = table.Column<long>(type: "bigint", nullable: false),
                QualityResultsJson = table.Column<string>(type: "jsonb", nullable: false),
                ResultJson = table.Column<string>(type: "jsonb", nullable: true),
                Error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CreatedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                NextAttemptAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_dataops_pipeline_runs", x => x.Id);
                table.ForeignKey("FK_dataops_pipeline_runs_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_dataops_pipeline_runs_projects_ProjectId", x => x.ProjectId,
                    principalSchema: "platform_workspace", principalTable: "projects",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_dataops_pipeline_runs_pipeline_versions_PipelineVersionId", x => x.PipelineVersionId,
                    principalSchema: "platform_dataops", principalTable: "pipeline_versions",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_dataops_pipeline_runs_environments_EnvironmentId", x => x.EnvironmentId,
                    principalSchema: "platform_workspace", principalTable: "environments",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_dataops_pipeline_runs_Status", "\"Status\" IN ('queued', 'running', 'succeeded', 'failed', 'cancel_requested', 'cancelled')");
                table.CheckConstraint("CK_dataops_pipeline_runs_Attempts", "\"Attempts\" >= 0");
            });
        migrationBuilder.CreateIndex("IX_dataops_pipeline_runs_TenantId_IdempotencyKey",
            "pipeline_runs", new[] { "TenantId", "IdempotencyKey" }, schema: "platform_dataops", unique: true);
        migrationBuilder.CreateIndex("IX_dataops_pipeline_runs_Status_NextAttemptAtUtc_CreatedAtUtc",
            "pipeline_runs", new[] { "Status", "NextAttemptAtUtc", "CreatedAtUtc" }, schema: "platform_dataops");
        migrationBuilder.CreateIndex("IX_dataops_pipeline_runs_PipelineVersionId_CreatedAtUtc",
            "pipeline_runs", new[] { "PipelineVersionId", "CreatedAtUtc" }, schema: "platform_dataops");
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("pipeline_runs", "platform_dataops");
}
