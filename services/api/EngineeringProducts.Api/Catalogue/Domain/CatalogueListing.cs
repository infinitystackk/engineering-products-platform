namespace EngineeringProducts.Api.Catalogue.Domain;

/// <summary>
/// Public-facing listing metadata. ProductId is a stable registry identifier;
/// the Catalogue module intentionally owns no cross-schema EF relationship.
/// </summary>
public sealed class CatalogueListing
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public required string Category { get; set; }
    public required string Summary { get; set; }
    public int PriceMinorUnits { get; set; }
    public string Currency { get; set; } = "USD";
    public bool IsPublished { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
