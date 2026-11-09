using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261109130000_AddInfrastructureExecutionJobs")]
public sealed class AddInfrastructureExecutionJobs : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "execution_jobs",
            schema: "platform_iac",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Operation = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                InputJson = table.Column<string>(type: "jsonb", nullable: false),
                ResultJson = table.Column<string>(type: "jsonb", nullable: true),
                Error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_execution_jobs", x => x.Id);
                table.ForeignKey("FK_iac_execution_jobs_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_iac_execution_jobs_workspaces_WorkspaceId", x => x.WorkspaceId,
                    principalSchema: "platform_iac", principalTable: "workspaces",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_iac_execution_jobs_Operation", "\"Operation\" IN ('validate')");
                table.CheckConstraint("CK_iac_execution_jobs_Status", "\"Status\" IN ('pending', 'running', 'succeeded', 'failed')");
                table.CheckConstraint("CK_iac_execution_jobs_Attempts", "\"Attempts\" >= 0");
            });

        migrationBuilder.CreateIndex("IX_execution_jobs_TenantId_CreatedAtUtc", "execution_jobs",
            new[] { "TenantId", "CreatedAtUtc" }, schema: "platform_iac");
        migrationBuilder.CreateIndex("IX_execution_jobs_Status_CreatedAtUtc", "execution_jobs",
            new[] { "Status", "CreatedAtUtc" }, schema: "platform_iac");
        migrationBuilder.CreateIndex("IX_execution_jobs_WorkspaceId", "execution_jobs",
            "WorkspaceId", schema: "platform_iac");
        migrationBuilder.CreateIndex("IX_execution_jobs_WorkspaceId_Operation", "execution_jobs",
            new[] { "WorkspaceId", "Operation" }, schema: "platform_iac", unique: true,
            filter: "\"Status\" IN ('pending', 'running')");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("execution_jobs", "platform_iac");
}
