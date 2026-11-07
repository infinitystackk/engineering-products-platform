namespace EngineeringProducts.Api.Workspaces.Domain;

public sealed class PlatformProject
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = "active";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
