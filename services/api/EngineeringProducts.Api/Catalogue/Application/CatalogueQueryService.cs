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
                item.product.Description,
                item.listing.Summary,
                item.listing.Category,
                item.release!.Version,
                item.release.PublishedAtUtc.GetValueOrDefault(),
                item.listing.PriceMinorUnits,
                item.listing.Currency,
                item.release.ArtifactSha256))
            .ToListAsync(cancellationToken);
    }

    public async Task<CatalogueProductSearchResponse> SearchPublishedProductsAsync(
        string? search,
        string? category,
        string? currency,
        int page,
        int pageSize,
        string sort,
        CancellationToken cancellationToken)
    {
        var query = dbContext.CatalogueListings.AsNoTracking()
            .Where(listing => listing.IsPublished)
            .Join(dbContext.Products.AsNoTracking(), listing => listing.ProductId, product => product.Id,
                (listing, product) => new { listing, product })
            .Select(item => new
            {
                item.listing,
                item.product,
                release = dbContext.ProductReleases.AsNoTracking()
                    .Where(release => release.ProductId == item.product.Id && release.Status == "published" && release.PublishedAtUtc != null)
                    .OrderByDescending(release => release.PublishedAtUtc)
                    .FirstOrDefault()
            })
            .Where(item => item.release != null);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(item => item.product.Name.ToLower().Contains(term) ||
                item.product.Description.ToLower().Contains(term) || item.listing.Summary.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(item => item.listing.Category == category);
        if (!string.IsNullOrWhiteSpace(currency)) query = query.Where(item => item.listing.Currency == currency);

        var totalCount = await query.CountAsync(cancellationToken);
        var ordered = sort switch
        {
            "name" => query.OrderBy(item => item.product.Name).ThenBy(item => item.product.Slug),
            "newest" => query.OrderByDescending(item => item.release!.PublishedAtUtc).ThenBy(item => item.product.Name),
            "price-low" => query.OrderBy(item => item.listing.PriceMinorUnits).ThenBy(item => item.product.Name),
            "price-high" => query.OrderByDescending(item => item.listing.PriceMinorUnits).ThenBy(item => item.product.Name),
            _ => query.OrderBy(item => item.listing.SortOrder).ThenBy(item => item.product.Name)
        };

        var items = await ordered.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(item => new CatalogueProductResponse(
                item.product.Slug,
                item.product.Name,
                item.product.Description,
                item.listing.Summary,
                item.listing.Category,
                item.release!.Version,
                item.release.PublishedAtUtc.GetValueOrDefault(),
                item.listing.PriceMinorUnits,
                item.listing.Currency,
                item.release.ArtifactSha256))
            .ToListAsync(cancellationToken);

        return new CatalogueProductSearchResponse(items, page, pageSize, totalCount,
            totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize));
    }

    public async Task<IReadOnlyList<string>> GetPublishedCategoriesAsync(CancellationToken cancellationToken) =>
        await dbContext.CatalogueListings.AsNoTracking()
            .Where(listing => listing.IsPublished && dbContext.ProductReleases.Any(release =>
                release.ProductId == listing.ProductId && release.Status == "published" && release.PublishedAtUtc != null))
            .Select(listing => listing.Category)
            .Distinct()
            .OrderBy(category => category)
            .ToListAsync(cancellationToken);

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
                product.Description,
                listing.Summary,
                listing.Category,
                release.Version,
                release.PublishedAtUtc.GetValueOrDefault(),
                listing.PriceMinorUnits,
                listing.Currency,
                release.ArtifactSha256)
        ).FirstOrDefaultAsync(cancellationToken);
    }
}
