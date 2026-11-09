namespace EngineeringProducts.Api.MLOps.Domain;

public sealed class MLOpsModelVersion
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid ArtifactId { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public int Version { get; set; }
    public required string Framework { get; set; }
    public required string Task { get; set; }
    public required string ModelFormat { get; set; }
    public required string ArtifactSha256 { get; set; }
    public required string MetadataJson { get; set; }
    public required string CreatedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
