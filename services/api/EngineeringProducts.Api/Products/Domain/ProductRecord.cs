namespace EngineeringProducts.Api.Products.Domain;

public sealed class ProductRecord
{
    public Guid Id { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public Guid? OwnerTenantId { get; set; }
    public Guid? OwnerUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
