using EngineeringProducts.Api.Catalogue.Application;

namespace EngineeringProducts.Api.Catalogue.Api;

public static class CatalogueEndpoints
{
    public static IEndpointRouteBuilder MapCatalogueEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/catalogue/products");

        group.MapGet("/categories", async (CatalogueQueryService catalogue, CancellationToken cancellationToken) =>
            Results.Ok(await catalogue.GetPublishedCategoriesAsync(cancellationToken)))
            .WithName("GetPublishedCatalogueCategories");

        group.MapGet("/search", async (
            string? q,
            string? category,
            string? currency,
            string? sort,
            int? page,
            int? pageSize,
            CatalogueQueryService catalogue,
            CancellationToken cancellationToken) =>
        {
            var currentPage = page ?? 1;
            var currentPageSize = pageSize ?? 12;
            var currentSort = sort?.Trim().ToLowerInvariant() ?? "relevance";
            var errors = new Dictionary<string, string[]>();
            if (currentPage is < 1 or > 10000) errors["page"] = ["Page must be between 1 and 10000."];
            if (currentPageSize is < 1 or > 48) errors["pageSize"] = ["Page size must be between 1 and 48."];
            if (q?.Length > 100) errors["q"] = ["Search text must be at most 100 characters."];
            if (category?.Length > 120) errors["category"] = ["Category must be at most 120 characters."];
            if (currency is not null && !System.Text.RegularExpressions.Regex.IsMatch(currency, "^[A-Za-z]{3}$"))
                errors["currency"] = ["Currency must be a three-letter ISO code."];
            if (currentSort is not ("relevance" or "name" or "newest" or "price-low" or "price-high"))
                errors["sort"] = ["Sort must be relevance, name, newest, price-low, or price-high."];
            if ((currentSort is "price-low" or "price-high") && string.IsNullOrWhiteSpace(currency))
                errors["currency"] = ["Choose a currency before sorting by price."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var result = await catalogue.SearchPublishedProductsAsync(q, category, currency?.ToUpperInvariant(),
                currentPage, currentPageSize, currentSort, cancellationToken);
            return Results.Ok(result);
        }).WithName("SearchPublishedCatalogueProducts");

        group.MapGet("/", async (
            string? category,
            CatalogueQueryService catalogue,
            CancellationToken cancellationToken) =>
        {
            var products = await catalogue.GetPublishedProductsAsync(category, cancellationToken);
            return Results.Ok(products);
        })
        .WithName("GetPublishedCatalogueProducts");

        group.MapGet("/{slug}", async (
            string slug,
            CatalogueQueryService catalogue,
            CancellationToken cancellationToken) =>
        {
            var product = await catalogue.GetPublishedProductAsync(slug, cancellationToken);
            return product is null ? Results.NotFound() : Results.Ok(product);
        })
        .WithName("GetPublishedCatalogueProduct");

        return endpoints;
    }
}
