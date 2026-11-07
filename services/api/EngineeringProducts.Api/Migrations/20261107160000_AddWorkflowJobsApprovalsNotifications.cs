using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107160000_AddWorkflowJobsApprovalsNotifications")]
public sealed class AddWorkflowJobsApprovalsNotifications : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("platform_workflows");
        migrationBuilder.EnsureSchema("platform_jobs");
        migrationBuilder.EnsureSchema("platform_approvals");
        migrationBuilder.EnsureSchema("platform_notifications");

        migrationBuilder.CreateTable(
            name: "workflow_definitions",
            schema: "platform_workflows",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                DefinitionJson = table.Column<string>(type: "jsonb", nullable: false),
                CreatedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_workflow_definitions", x => x.Id);
                table.ForeignKey("FK_workflow_definitions_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "approval_requests",
            schema: "platform_approvals",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                RequiredRole = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Resource = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                DecidedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                DecisionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DecidedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_approval_requests", x => x.Id);
                table.ForeignKey("FK_approval_requests_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_approval_requests_Status", "\"Status\" IN ('pending', 'approved', 'rejected')");
            });

        migrationBuilder.CreateTable(
            name: "notifications",
            schema: "platform_notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                RecipientSubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                IsRead = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ReadAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_notifications", x => x.Id);
                table.ForeignKey("FK_notifications_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "jobs",
            schema: "platform_jobs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                WorkflowDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("PK_jobs", x => x.Id);
                table.ForeignKey("FK_jobs_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_jobs_workflow_definitions_WorkflowDefinitionId", x => x.WorkflowDefinitionId,
                    principalSchema: "platform_workflows", principalTable: "workflow_definitions", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_jobs_Status", "\"Status\" IN ('pending', 'running', 'completed', 'failed')");
                table.CheckConstraint("CK_jobs_Attempts", "\"Attempts\" >= 0");
            });

        migrationBuilder.CreateIndex("IX_workflow_definitions_TenantId_Name_Version", "workflow_definitions",
            new[] { "TenantId", "Name", "Version" }, schema: "platform_workflows", unique: true);
        migrationBuilder.CreateIndex("IX_workflow_definitions_TenantId", "workflow_definitions", "TenantId", schema: "platform_workflows");
        migrationBuilder.CreateIndex("IX_approval_requests_TenantId_Status_CreatedAtUtc", "approval_requests",
            new[] { "TenantId", "Status", "CreatedAtUtc" }, schema: "platform_approvals");
        migrationBuilder.CreateIndex("IX_notifications_TenantId_RecipientSubjectId_CreatedAtUtc", "notifications",
            new[] { "TenantId", "RecipientSubjectId", "CreatedAtUtc" }, schema: "platform_notifications");
        migrationBuilder.CreateIndex("IX_notifications_TenantId_RecipientSubjectId_IsRead", "notifications",
            new[] { "TenantId", "RecipientSubjectId", "IsRead" }, schema: "platform_notifications");
        migrationBuilder.CreateIndex("IX_jobs_TenantId_Status_CreatedAtUtc", "jobs",
            new[] { "TenantId", "Status", "CreatedAtUtc" }, schema: "platform_jobs");
        migrationBuilder.CreateIndex("IX_jobs_WorkflowDefinitionId", "jobs", "WorkflowDefinitionId", schema: "platform_jobs");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("jobs", "platform_jobs");
        migrationBuilder.DropTable("notifications", "platform_notifications");
        migrationBuilder.DropTable("approval_requests", "platform_approvals");
        migrationBuilder.DropTable("workflow_definitions", "platform_workflows");
        migrationBuilder.DropSchema("platform_jobs");
        migrationBuilder.DropSchema("platform_notifications");
        migrationBuilder.DropSchema("platform_approvals");
        migrationBuilder.DropSchema("platform_workflows");
    }
}