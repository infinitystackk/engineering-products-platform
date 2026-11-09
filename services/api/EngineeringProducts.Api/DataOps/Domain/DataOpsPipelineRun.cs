namespace EngineeringProducts.Api.DataOps.Domain;

public sealed class DataOpsPipelineRun
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid PipelineVersionId { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string IdempotencyKey { get; set; }
    public required string Status { get; set; }
    public int Attempts { get; set; }
    public long RowsRead { get; set; }
    public long RowsWritten { get; set; }
    public string QualityResultsJson { get; set; } = "[]";
    public string? ResultJson { get; set; }
    public string? Error { get; set; }
    public required string CreatedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset NextAttemptAtUtc { get; set; }
}
