using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Data;

public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // New Product Registry entities use this schema unless explicitly assigned elsewhere.
        modelBuilder.HasDefaultSchema("product_registry");
        base.OnModelCreating(modelBuilder);
    }
}
