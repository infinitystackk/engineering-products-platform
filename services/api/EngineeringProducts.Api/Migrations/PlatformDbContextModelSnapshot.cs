using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Products.Domain;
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
            entity.ToTable("products", "product_registry", table =>
                table.HasCheckConstraint("CK_products_LifecycleStatus", "\"LifecycleStatus\" IN ('draft', 'published')"));
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            entity.Property(x => x.Description).IsRequired().HasMaxLength(4000).HasColumnType("character varying(4000)");
            entity.Property(x => x.OwnerSubjectId).HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.LifecycleStatus).IsRequired().HasMaxLength(24).HasDefaultValue("published").HasColumnType("character varying(24)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => x.OwnerSubjectId);
        });

        modelBuilder.Entity<ProductRelease>(entity =>
        {
            entity.ToTable("product_releases", "product_registry", table =>
            {
                table.HasCheckConstraint("CK_product_releases_Status", "\"Status\" IN ('quarantined', 'validated', 'rejected', 'published')");
                table.HasCheckConstraint("CK_product_releases_ArtifactBytes", "\"ArtifactBytes\" >= 0");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.ProductId).HasColumnType("uuid");
            entity.Property(x => x.Version).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.ManifestJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.ArtifactSha256).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.ArtifactStorageKey).HasMaxLength(240).HasColumnType("character varying(240)");
            entity.Property(x => x.ValidationEvidenceJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.ArtifactBytes).HasColumnType("bigint");
            entity.Property(x => x.PublishedBySubjectId).HasMaxLength(200).HasColumnType("character varying(200)");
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
            entity.ToTable("listings", "catalogue");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.ProductId).HasColumnType("uuid");
            entity.Property(x => x.Category).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Summary).IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.IsPublished).HasColumnType("boolean");
            entity.Property(x => x.SortOrder).HasColumnType("integer");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.ProductId).IsUnique();
            entity.HasIndex(x => new { x.IsPublished, x.Category, x.SortOrder });
        });
    }
}
