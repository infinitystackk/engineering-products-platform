namespace EngineeringProducts.Api.IaC.Domain;

public sealed class InfrastructureExecutionJob
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid WorkspaceId { get; set; }
    public required string Operation { get; set; }
    public required string Status { get; set; }
    public required string InputJson { get; set; }
    public string? ResultJson { get; set; }
    public string? Error { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}
