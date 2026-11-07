namespace EngineeringProducts.Api.Workflows.Domain;

public sealed class PlatformWorkflowDefinition
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public int Version { get; set; }
    public required string DefinitionJson { get; set; }
    public required string CreatedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}