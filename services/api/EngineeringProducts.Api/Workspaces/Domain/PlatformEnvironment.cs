namespace EngineeringProducts.Api.Workspaces.Domain;

public sealed class PlatformEnvironment
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public required string Tier { get; set; }
    public string Status { get; set; } = "active";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
