using EngineeringProducts.Api.Catalogue.Contracts;
using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Catalogue.Application;

public sealed class CatalogueQueryService(PlatformDbContext dbContext)
{
    public async Task<IReadOnlyList<CatalogueProductResponse>> GetPublishedProductsAsync(
        string? category,
        CancellationToken cancellationToken)
    {
        var query =
            from listing in dbContext.CatalogueListings.AsNoTracking()
            join product in dbContext.Products.AsNoTracking() on listing.ProductId equals product.Id
            join release in dbContext.ProductReleases.AsNoTracking() on product.Id equals release.ProductId
            where listing.IsPublished && release.Status == "published" && release.PublishedAtUtc != null
            select new { listing, product, release };

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(x => x.listing.Category == category);

        return await query
            .OrderBy(x => x.listing.SortOrder)
            .ThenBy(x => x.product.Name)
            .ThenByDescending(x => x.release.PublishedAtUtc)
            .Select(x => new CatalogueProductResponse(
                x.product.Slug,
                x.product.Name,
                x.listing.Summary,
                x.listing.Category,
                x.release.Version,
                x.release.PublishedAtUtc!.Value))
            .ToListAsync(cancellationToken);
    }

    public async Task<CatalogueProductResponse?> GetPublishedProductAsync(
        string slug,
        CancellationToken cancellationToken)
    {
        return await (
            from listing in dbContext.CatalogueListings.AsNoTracking()
            join product in dbContext.Products.AsNoTracking() on listing.ProductId equals product.Id
            join release in dbContext.ProductReleases.AsNoTracking() on product.Id equals release.ProductId
            where listing.IsPublished && product.Slug == slug &&
                  release.Status == "published" && release.PublishedAtUtc != null
            orderby release.PublishedAtUtc descending
            select new CatalogueProductResponse(
                product.Slug,
                product.Name,
                listing.Summary,
                listing.Category,
                release.Version,
                release.PublishedAtUtc.Value)
        ).FirstOrDefaultAsync(cancellationToken);
    }
}
