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
        var query = dbContext.CatalogueListings.AsNoTracking()
            .Where(listing => listing.IsPublished)
            .Join(
                dbContext.Products.AsNoTracking(),
                listing => listing.ProductId,
                product => product.Id,
                (listing, product) => new { listing, product })
            .Select(item => new
            {
                item.listing,
                item.product,
                release = dbContext.ProductReleases.AsNoTracking()
                    .Where(release =>
                        release.ProductId == item.product.Id &&
                        release.Status == "published" &&
                        release.PublishedAtUtc != null)
                    .OrderByDescending(release => release.PublishedAtUtc)
                    .FirstOrDefault()
            })
            .Where(item => item.release != null);

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(item => item.listing.Category == category);

        return await query
            .OrderBy(item => item.listing.SortOrder)
            .ThenBy(item => item.product.Name)
            .Select(item => new CatalogueProductResponse(
                item.product.Slug,
                item.product.Name,
                item.listing.Summary,
                item.listing.Category,
                item.release!.Version,
                item.release.PublishedAtUtc!.Value,
                item.listing.PriceMinorUnits,
                item.listing.Currency))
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
                release.PublishedAtUtc.Value,
                listing.PriceMinorUnits,
                listing.Currency)
        ).FirstOrDefaultAsync(cancellationToken);
    }
}
