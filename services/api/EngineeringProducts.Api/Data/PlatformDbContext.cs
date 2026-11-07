using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Products.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Data;

public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options) : DbContext(options)
{
    public DbSet<ProductRecord> Products => Set<ProductRecord>();
    public DbSet<ProductRelease> ProductReleases => Set<ProductRelease>();
    public DbSet<CatalogueListing> CatalogueListings => Set<CatalogueListing>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("product_registry");

        modelBuilder.Entity<ProductRecord>(entity =>
        {
            entity.ToTable("products", "product_registry", table =>
                table.HasCheckConstraint("CK_products_LifecycleStatus", "\"LifecycleStatus\" IN ('draft', 'published')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            entity.Property(x => x.OwnerSubjectId).HasMaxLength(200);
            entity.Property(x => x.LifecycleStatus).HasMaxLength(24).HasDefaultValue("published").IsRequired();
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
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Version).HasMaxLength(80).IsRequired();
            entity.Property(x => x.ManifestJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ArtifactSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.ArtifactStorageKey).HasMaxLength(240);
            entity.Property(x => x.ValidationEvidenceJson).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(x => x.PublishedBySubjectId).HasMaxLength(200);
            entity.HasIndex(x => new { x.ProductId, x.Version }).IsUnique();
            entity.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CatalogueListing>(entity =>
        {
            entity.ToTable("listings", "catalogue");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Category).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(1000).IsRequired();
            entity.HasIndex(x => x.ProductId).IsUnique();
            entity.HasIndex(x => new { x.IsPublished, x.Category, x.SortOrder });
        });

        base.OnModelCreating(modelBuilder);
    }
}
