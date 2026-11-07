namespace EngineeringProducts.Api.Products.Domain;

public sealed class ProductRelease
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public required string Version { get; set; }
    public required string ManifestJson { get; set; }
    public required string ArtifactSha256 { get; set; }
    public required string Status { get; set; }
    public string? ArtifactStorageKey { get; set; }
    public string ValidationEvidenceJson { get; set; } = "[]";
    public long ArtifactBytes { get; set; }
    public string? PublishedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }

    public ProductRecord? Product { get; set; }
}
