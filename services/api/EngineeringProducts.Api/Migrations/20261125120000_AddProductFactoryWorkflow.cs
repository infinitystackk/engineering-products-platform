using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProductFactoryWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "product_factory");

            migrationBuilder.CreateTable(
                name: "agent_executions",
                schema: "product_factory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Agent = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    InputJson = table.Column<string>(type: "jsonb", nullable: false),
                    OutputJson = table.Column<string>(type: "jsonb", nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Attempt = table.Column<int>(type: "integer", nullable: false),
                    TokenCount = table.Column<int>(type: "integer", nullable: false),
                    EstimatedCostUsd = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_agent_executions", x => x.Id);
                    table.CheckConstraint("CK_product_factory_execution_cost", "\"EstimatedCostUsd\" >= 0");
                    table.CheckConstraint("CK_product_factory_execution_tokens", "\"TokenCount\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "problems",
                schema: "product_factory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "character varying(1200)", maxLength: 1200, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Confidence = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FrequencyAssessment = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CurrentWorkarounds = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ExistingSolutionsJson = table.Column<string>(type: "jsonb", nullable: false),
                    SolutionGap = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    AutomationPotential = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    SecurityImplications = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    AffectedRolesJson = table.Column<string>(type: "jsonb", nullable: false),
                    OpportunityScore = table.Column<int>(type: "integer", nullable: true),
                    ScoreFactorsJson = table.Column<string>(type: "jsonb", nullable: true),
                    ScoringRationale = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Complexity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    RecommendedPriceMinorUnits = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    FirstDiscoveredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastResearchedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_problems", x => x.Id);
                    table.CheckConstraint("CK_product_factory_problems_price", "\"RecommendedPriceMinorUnits\" BETWEEN 0 AND 1000000");
                });

            migrationBuilder.CreateTable(
                name: "evidence",
                schema: "product_factory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProblemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    SourceTitle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Summary = table.Column<string>(type: "character varying(1200)", maxLength: 1200, nullable: false),
                    Repository = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RetrievedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_evidence_problems_ProblemId",
                        column: x => x.ProblemId,
                        principalSchema: "product_factory",
                        principalTable: "problems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "product_drafts",
                schema: "product_factory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProblemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Slug = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Category = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    PriceMinorUnits = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ArtifactRelativePath = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ArtifactSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TestReportJson = table.Column<string>(type: "jsonb", nullable: false),
                    ManifestJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_drafts", x => x.Id);
                    table.CheckConstraint("CK_product_factory_draft_currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("CK_product_factory_draft_price", "\"PriceMinorUnits\" BETWEEN 0 AND 1000000");
                    table.ForeignKey(
                        name: "FK_product_drafts_problems_ProblemId",
                        column: x => x.ProblemId,
                        principalSchema: "product_factory",
                        principalTable: "problems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "solutions",
                schema: "product_factory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProblemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false),
                    Technology = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Architecture = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                    AcceptanceCriteriaJson = table.Column<string>(type: "jsonb", nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Authorship = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_solutions_problems_ProblemId",
                        column: x => x.ProblemId,
                        principalSchema: "product_factory",
                        principalTable: "problems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_agent_executions_TenantId_Agent_Status_StartedAtUtc",
                schema: "product_factory",
                table: "agent_executions",
                columns: new[] { "TenantId", "Agent", "Status", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_evidence_ProblemId_Repository",
                schema: "product_factory",
                table: "evidence",
                columns: new[] { "ProblemId", "Repository" });

            migrationBuilder.CreateIndex(
                name: "IX_evidence_TenantId_Source_ExternalId",
                schema: "product_factory",
                table: "evidence",
                columns: new[] { "TenantId", "Source", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_problems_TenantId_Fingerprint",
                schema: "product_factory",
                table: "problems",
                columns: new[] { "TenantId", "Fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_problems_TenantId_Status_OpportunityScore",
                schema: "product_factory",
                table: "problems",
                columns: new[] { "TenantId", "Status", "OpportunityScore" });

            migrationBuilder.CreateIndex(
                name: "IX_product_drafts_ProblemId",
                schema: "product_factory",
                table: "product_drafts",
                column: "ProblemId");

            migrationBuilder.CreateIndex(
                name: "IX_product_drafts_TenantId_Slug_Version",
                schema: "product_factory",
                table: "product_drafts",
                columns: new[] { "TenantId", "Slug", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_drafts_TenantId_Status_CreatedAtUtc",
                schema: "product_factory",
                table: "product_drafts",
                columns: new[] { "TenantId", "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_solutions_ProblemId_CreatedAtUtc",
                schema: "product_factory",
                table: "solutions",
                columns: new[] { "ProblemId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "agent_executions",
                schema: "product_factory");

            migrationBuilder.DropTable(
                name: "evidence",
                schema: "product_factory");

            migrationBuilder.DropTable(
                name: "product_drafts",
                schema: "product_factory");

            migrationBuilder.DropTable(
                name: "solutions",
                schema: "product_factory");

            migrationBuilder.DropTable(
                name: "problems",
                schema: "product_factory");
        }
    }
}
