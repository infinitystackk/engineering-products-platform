namespace EngineeringProducts.Api.Products.Contracts;

/// <summary>
/// Stable metadata contract embedded in every generated product package.
/// SchemaVersion is independent of the product's semantic version.
/// </summary>
public sealed record ProductManifest(
    string SchemaVersion,
    string ProductSlug,
    string Version,
    string Title,
    string Description,
    string Category,
    string PackageFormat,
    string ArtifactFileName,
    string Sha256);
