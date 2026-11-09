namespace EngineeringProducts.Api.IaC.Domain;

public sealed class InfrastructureWorkspace
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ProjectId { get; set; }
    public required string Name { get; set; }
    public required string Provider { get; set; }
    public required string Environment { get; set; }
    public required string Region { get; set; }
    public required string ConfigurationJson { get; set; }
    public required string PackageSha256 { get; set; }
    public string Status { get; set; } = "active";
    public required string CreatedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
