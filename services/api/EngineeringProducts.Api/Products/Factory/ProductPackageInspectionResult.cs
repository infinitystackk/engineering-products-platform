namespace EngineeringProducts.Api.Products.Factory;

public sealed record ProductPackageInspectionResult(
    bool IsValid,
    IReadOnlyList<string> Errors,
    string ActualSha256,
    long PackageBytes,
    int ArchiveEntryCount,
    long ExpandedBytes);
