namespace EngineeringProducts.Api.Artifacts.Domain;

public sealed class PlatformArtifact
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public required string Version { get; set; }
    public required string ContentType { get; set; }
    public required string Sha256 { get; set; }
    public long ByteLength { get; set; }
    public required string StorageKey { get; set; }
    public required string CreatedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}