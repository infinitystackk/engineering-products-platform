namespace EngineeringProducts.Api.MLOps.Domain;

public sealed class MLOpsEvaluation
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid ModelVersionId { get; set; }
    public Guid ReportArtifactId { get; set; }
    public required string DatasetFingerprint { get; set; }
    public required string Evaluator { get; set; }
    public required string MetricsJson { get; set; }
    public required string Status { get; set; }
    public required string CreatedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
