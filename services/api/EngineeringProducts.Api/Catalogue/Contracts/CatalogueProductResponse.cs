namespace EngineeringProducts.Api.Catalogue.Contracts;

public sealed record CatalogueProductResponse(
    string Slug,
    string Name,
    string Summary,
    string Category,
    string Version,
    DateTimeOffset PublishedAtUtc,
    int PriceMinorUnits,
    string Currency);
