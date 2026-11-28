namespace EngineeringProducts.Api.Catalogue.Contracts;

public sealed record CatalogueProductResponse(
    string Slug,
    string Name,
    string Description,
    string Summary,
    string Category,
    string Version,
    DateTimeOffset PublishedAtUtc,
    int PriceMinorUnits,
    string Currency,
    string ArtifactSha256);

public sealed record CatalogueProductSearchResponse(
    IReadOnlyList<CatalogueProductResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
