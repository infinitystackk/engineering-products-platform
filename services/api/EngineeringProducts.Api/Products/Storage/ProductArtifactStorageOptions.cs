namespace EngineeringProducts.Api.Products.Storage;

public sealed record ProductArtifactStorageOptions
{
    public string RootPath { get; init; } = Path.Combine(AppContext.BaseDirectory, "artifact-store");
}
