namespace EngineeringProducts.Api.Identity.Domain;

public sealed class PlatformTenant
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public ICollection<PlatformUser> Users { get; set; } = [];
}
