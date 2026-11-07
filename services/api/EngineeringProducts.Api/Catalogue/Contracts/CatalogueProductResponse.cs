namespace EngineeringProducts.Api.Catalogue.Contracts;

public sealed record CatalogueProductResponse(
    string Slug,
    string Name,
    string Description,
    string Summary,
    string Category,
    string Version,
    DateTimeOffset PublishedAtUtc,
    string ListingType,
    string[] Tags,
    string[] Screenshots,
    string[] DocumentationUrls,
    string[] SupportedPlatforms,
    string[] Dependencies,
    string PricingModel,
    decimal? PriceAmount,
    string Currency,
    string LicenseName,
    string? LicenseTermsUrl,
    string ReleaseNotes,
    string? VendorSlug,
    string? VendorName);
