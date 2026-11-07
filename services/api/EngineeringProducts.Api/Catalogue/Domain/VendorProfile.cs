namespace EngineeringProducts.Api.Catalogue.Domain;

public sealed class VendorProfile
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string VendorSubjectId { get; set; }
    public required string Slug { get; set; }
    public required string BusinessName { get; set; }
    public string? Website { get; set; }
    public required string Description { get; set; }
    public bool IsPublic { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
