namespace EngineeringProducts.ProductFactory.Worker;

public sealed record ProductBuildRequest(
    string ProductSlug,
    string Version,
    string Title,
    string Description,
    string Category,
    string PackageFormat = "zip",
    int PriceMinorUnits = 4900,
    string Currency = "USD");
