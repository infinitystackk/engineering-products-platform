using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
[Migration("20261107170000_AddTenantArtifactRegistry")]
public sealed class AddTenantArtifactRegistry : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("platform_artifacts");
        migrationBuilder.CreateTable(
            name: "artifacts",
            schema: "platform_artifacts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                Version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                ContentType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ByteLength = table.Column<long>(type: "bigint", nullable: false),
                StorageKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedBySubjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_artifacts", x => x.Id);
                table.ForeignKey("FK_artifacts_tenants_TenantId", x => x.TenantId,
                    principalSchema: "platform_identity", principalTable: "tenants", principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_artifacts_ByteLength", "\"ByteLength\" >= 0");
            });

        migrationBuilder.CreateIndex("IX_artifacts_TenantId_Name_Version", "artifacts",
            new[] { "TenantId", "Name", "Version" }, schema: "platform_artifacts", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("artifacts", "platform_artifacts");
        migrationBuilder.DropSchema("platform_artifacts");
    }
}