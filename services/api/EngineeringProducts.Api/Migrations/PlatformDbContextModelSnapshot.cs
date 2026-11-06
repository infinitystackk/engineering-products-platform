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
            entity.ToTable("products", "product_registry");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.Slug).HasMaxLength(120);
            entity.Property(x => x.Name).HasMaxLength(160);
            entity.Property(x => x.Description).HasMaxLength(4000);
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<ProductRelease>(entity =>
        {
            entity.ToTable("product_releases", "product_registry");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.Version).HasMaxLength(80);
            entity.Property(x => x.ManifestJson).HasColumnType("jsonb");
            entity.Property(x => x.ArtifactSha256).HasMaxLength(64);
            entity.Property(x => x.Status).HasMaxLength(24);
            entity.HasIndex(x => new { x.ProductId, x.Version }).IsUnique();
            entity.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CatalogueListing>(entity =>
        {
            entity.ToTable("listings", "catalogue");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.Category).HasMaxLength(120);
            entity.Property(x => x.Summary).HasMaxLength(1000);
            entity.HasIndex(x => x.ProductId).IsUnique();
            entity.HasIndex(x => new { x.IsPublished, x.Category, x.SortOrder });
        });
    }
}
