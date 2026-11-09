namespace EngineeringProducts.Api.MLOps.Domain;

public sealed class MLOpsPromotion
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid ModelVersionId { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string Stage { get; set; }
    public required string Status { get; set; }
    public required string CreatedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
