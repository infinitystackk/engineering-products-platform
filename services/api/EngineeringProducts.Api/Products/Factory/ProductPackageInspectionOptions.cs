namespace EngineeringProducts.Api.Products.Factory;

/// <summary>
/// Resource limits applied before an artifact can be considered for ingestion.
/// Defaults are deliberately conservative and must be revisited against real product sizes.
/// </summary>
public sealed record ProductPackageInspectionOptions
{
    public long MaxPackageBytes { get; init; } = 100L * 1024 * 1024;
    public int MaxArchiveEntries { get; init; } = 1_000;
    public long MaxExpandedBytes { get; init; } = 500L * 1024 * 1024;
    public long MaxEntryBytes { get; init; } = 100L * 1024 * 1024;
}
