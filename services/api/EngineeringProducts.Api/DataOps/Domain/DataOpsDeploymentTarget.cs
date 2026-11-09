namespace EngineeringProducts.Api.DataOps.Domain;

public sealed class DataOpsDeploymentTarget
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string Name { get; set; }
    public required string Provider { get; set; }
    public required string CiProvider { get; set; }
    public required string OidcIssuer { get; set; }
    public required string OidcSubject { get; set; }
    public required string OidcAudience { get; set; }
    public required string StateBackend { get; set; }
    public required string StateKey { get; set; }
    public bool RequireApproval { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
