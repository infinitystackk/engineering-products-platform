namespace EngineeringProducts.Api.DataOps.Domain;
public sealed class DataOpsPipelineVersion
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public int Version { get; set; }
    public required string Provider { get; set; }
    public required string PipelineType { get; set; }
    public required string DefinitionJson { get; set; }
    public required string DefinitionSha256 { get; set; }
    public required string ValidationStatus { get; set; }
    public required string CreatedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
