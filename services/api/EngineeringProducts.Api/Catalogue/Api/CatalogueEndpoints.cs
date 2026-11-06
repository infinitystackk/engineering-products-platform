using EngineeringProducts.Api.Catalogue.Application;

namespace EngineeringProducts.Api.Catalogue.Api;

public static class CatalogueEndpoints
{
    public static IEndpointRouteBuilder MapCatalogueEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/catalogue/products")
            .WithTags("Catalogue");

        group.MapGet("/", async (
            string? category,
            CatalogueQueryService catalogue,
            CancellationToken cancellationToken) =>
        {
            var products = await catalogue.GetPublishedProductsAsync(category, cancellationToken);
            return Results.Ok(products);
        })
        .WithName("GetPublishedCatalogueProducts")
        .WithSummary("List published products, optionally filtered by category.");

        group.MapGet("/{slug}", async (
            string slug,
            CatalogueQueryService catalogue,
            CancellationToken cancellationToken) =>
        {
            var product = await catalogue.GetPublishedProductAsync(slug, cancellationToken);
            return product is null ? Results.NotFound() : Results.Ok(product);
        })
        .WithName("GetPublishedCatalogueProduct")
        .WithSummary("Get the latest published version of a product.");

        return endpoints;
    }
}
