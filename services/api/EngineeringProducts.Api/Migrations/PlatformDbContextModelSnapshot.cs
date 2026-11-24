using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
public sealed class PlatformDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasAnnotation("ProductVersion", "10.0.13")
            .HasAnnotation("Relational:MaxIdentifierLength", 63)
            .HasAnnotation("Relational:DefaultSchema", "product_registry");

        modelBuilder.Entity<ProductRecord>(entity =>
        {
            entity.ToTable("products", "product_registry");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            entity.Property(x => x.Description).IsRequired().HasMaxLength(4000).HasColumnType("character varying(4000)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<ProductRelease>(entity =>
        {
            entity.ToTable("product_releases", "product_registry");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.ProductId).HasColumnType("uuid");
            entity.Property(x => x.Version).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.ManifestJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.ArtifactSha256).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.PublishedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ProductId, x.Version }).IsUnique();
            entity.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
        });

        modelBuilder.Entity<CatalogueListing>(entity =>
        {
            entity.ToTable("listings", "catalogue", table =>
            {
                table.HasCheckConstraint("CK_listings_PriceMinorUnits_Range", "\"PriceMinorUnits\" BETWEEN 0 AND 1000000");
                table.HasCheckConstraint("CK_listings_Currency_Code", "\"Currency\" ~ '^[A-Z]{3}$'");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.ProductId).HasColumnType("uuid");
            entity.Property(x => x.Category).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Summary).IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.PriceMinorUnits).HasColumnType("integer").HasDefaultValue(0);
            entity.Property(x => x.Currency).IsRequired().HasMaxLength(3).HasColumnType("character varying(3)").HasDefaultValue("USD");
            entity.Property(x => x.IsPublished).HasColumnType("boolean");
            entity.Property(x => x.SortOrder).HasColumnType("integer");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.ProductId).IsUnique();
            entity.HasIndex(x => new { x.IsPublished, x.Category, x.SortOrder });
        });

        modelBuilder.Entity<PlatformTenant>(entity =>
        {
            entity.ToTable("tenants", "platform_identity");
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<PlatformUser>(entity =>
        {
            entity.ToTable("users", "platform_identity");
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.Email).IsRequired().HasMaxLength(254).HasColumnType("character varying(254)");
            entity.Property(x => x.NormalizedEmail).IsRequired().HasMaxLength(254).HasColumnType("character varying(254)");
            entity.Property(x => x.DisplayName).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.PasswordHash).IsRequired().HasMaxLength(512).HasColumnType("character varying(512)");
            entity.Property(x => x.TenantRole).IsRequired().HasMaxLength(32).HasColumnType("character varying(32)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.NormalizedEmail).IsUnique();
            entity.HasIndex(x => x.TenantId);
            entity.HasOne(x => x.Tenant).WithMany(x => x.Users)
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformAuditEvent>(entity =>
        {
            entity.ToTable("audit_events", "platform_identity");
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.ActorUserId).HasColumnType("uuid");
            entity.Property(x => x.Action).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.Target).IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            entity.Property(x => x.Outcome).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ActorUserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<PlatformProject>(entity =>
        {
            entity.ToTable("projects", "platform_workspace");
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Description).IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Status, x.Name });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformEnvironment>(entity =>
        {
            entity.ToTable("environments", "platform_workspace");
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.ProjectId).HasColumnType("uuid");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.Tier).IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ProjectId, x.Slug }).IsUnique();
            entity.HasIndex(x => new { x.ProjectId, x.Status, x.Tier });
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
