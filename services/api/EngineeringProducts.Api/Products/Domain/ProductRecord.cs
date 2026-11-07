namespace EngineeringProducts.Api.Products.Domain;

public sealed class ProductRecord
{
    public Guid Id { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? OwnerSubjectId { get; set; }
    public string LifecycleStatus { get; set; } = "published";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
