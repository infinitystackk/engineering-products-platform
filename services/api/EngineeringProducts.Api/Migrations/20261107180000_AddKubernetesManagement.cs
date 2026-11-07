using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107180000_AddKubernetesManagement")]
public sealed class AddKubernetesManagement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("platform_kubernetes");
        migrationBuilder.CreateTable(
            name: "clusters",
            schema: "platform_kubernetes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                CredentialSecretId = table.Column<Guid>(type: "uuid", nullable: false),
                ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Endpoint = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                KubernetesVersion = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                LastConnectedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_clusters", x => x.Id);
                table.ForeignKey("FK_clusters_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_clusters_secrets_CredentialSecretId", x => x.CredentialSecretId,
                    principalSchema: "platform_secrets", principalTable: "secrets",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_clusters_projects_ProjectId", x => x.ProjectId,
                    principalSchema: "platform_workspace", principalTable: "projects",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_kubernetes_clusters_Status",
                    "\"Status\" IN ('configured', 'connected', 'connection-failed', 'disabled')");
            });

        migrationBuilder.CreateTable(
            name: "inventory_snapshots",
            schema: "platform_kubernetes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                ClusterId = table.Column<Guid>(type: "uuid", nullable: false),
                InventoryJson = table.Column<string>(type: "jsonb", nullable: false),
                NamespaceCount = table.Column<int>(type: "integer", nullable: false),
                NodeCount = table.Column<int>(type: "integer", nullable: false),
                PodCount = table.Column<int>(type: "integer", nullable: false),
                DeploymentCount = table.Column<int>(type: "integer", nullable: false),
                CapturedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_inventory_snapshots", x => x.Id);
                table.ForeignKey("FK_inventory_snapshots_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_inventory_snapshots_clusters_ClusterId", x => x.ClusterId,
                    principalSchema: "platform_kubernetes", principalTable: "clusters",
                    principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_clusters_TenantId_Name", "clusters",
            new[] { "TenantId", "Name" }, schema: "platform_kubernetes", unique: true);
        migrationBuilder.CreateIndex("IX_clusters_CredentialSecretId", "clusters",
            "CredentialSecretId", schema: "platform_kubernetes");
        migrationBuilder.CreateIndex("IX_clusters_ProjectId", "clusters",
            "ProjectId", schema: "platform_kubernetes");
        migrationBuilder.CreateIndex("IX_inventory_snapshots_TenantId_ClusterId_CapturedAtUtc", "inventory_snapshots",
            new[] { "TenantId", "ClusterId", "CapturedAtUtc" }, schema: "platform_kubernetes");
        migrationBuilder.CreateIndex("IX_inventory_snapshots_ClusterId", "inventory_snapshots",
            "ClusterId", schema: "platform_kubernetes");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("inventory_snapshots", "platform_kubernetes");
        migrationBuilder.DropTable("clusters", "platform_kubernetes");
        migrationBuilder.DropSchema("platform_kubernetes");
    }
}
