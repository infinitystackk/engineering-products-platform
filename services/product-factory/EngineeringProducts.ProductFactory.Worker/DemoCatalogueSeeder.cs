using System.Text.Json;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Products.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.ProductFactory.Worker;

internal static class DemoCatalogueSeeder
{
    public static async Task SeedAsync(ProductBuildRequest request, ProductPackageBuildResult build)
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Demo catalogue seeding is only allowed in the Development environment.");

        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Set ConnectionStrings__Postgres to seed the demo catalogue.");

        var options = new DbContextOptionsBuilder<PlatformDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        await using var db = new PlatformDbContext(options);
        var now = DateTimeOffset.UtcNow;

        var product = await db.Products.SingleOrDefaultAsync(x => x.Slug == request.ProductSlug);
        if (product is null)
        {
            product = new ProductRecord
            {
                Id = Guid.NewGuid(),
                Slug = request.ProductSlug,
                Name = request.Title,
                Description = request.Description,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Products.Add(product);
        }
        else
        {
            product.Name = request.Title;
            product.Description = request.Description;
            product.UpdatedAtUtc = now;
        }

        var manifestJson = JsonSerializer.Serialize(build.Manifest, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        var release = await db.ProductReleases.SingleOrDefaultAsync(x =>
            x.ProductId == product.Id && x.Version == request.Version);
        if (release is null)
        {
            release = new ProductRelease
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                Version = request.Version,
                ManifestJson = manifestJson,
                ArtifactSha256 = build.Sha256,
                Status = "published",
                CreatedAtUtc = now,
                PublishedAtUtc = now
            };
            db.ProductReleases.Add(release);
        }
        else if (release.Status != "published" || release.ArtifactSha256 != build.Sha256 || release.ManifestJson != manifestJson)
        {
            throw new InvalidOperationException("The existing product version differs from this demo build; published releases cannot be replaced.");
        }

        var listing = await db.CatalogueListings.SingleOrDefaultAsync(x => x.ProductId == product.Id);
        if (listing is null)
        {
            db.CatalogueListings.Add(new CatalogueListing
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                Category = request.Category,
                Summary = request.Description,
                PriceMinorUnits = request.PriceMinorUnits,
                Currency = request.Currency,
                IsPublished = true,
                SortOrder = 10,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
        }
        else
        {
            listing.Category = request.Category;
            listing.Summary = request.Description;
            listing.PriceMinorUnits = request.PriceMinorUnits;
            listing.Currency = request.Currency;
            listing.IsPublished = true;
            listing.UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync();
    }
}
