using EngineeringProducts.Api.Products.Contracts;

namespace EngineeringProducts.ProductFactory.Worker;

public sealed record ProductPackageBuildResult(
    string ArtifactPath,
    string ManifestPath,
    ProductManifest Manifest,
    string Sha256,
    long PackageBytes,
    int FileCount);
