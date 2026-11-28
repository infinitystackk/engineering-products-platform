namespace EngineeringProducts.Api.Commerce.Domain;

/// <summary>A local-only simulated checkout record. It never represents a real charge.</summary>
public sealed class CommercePurchase
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public Guid ProductId { get; set; }
    public Guid ProductReleaseId { get; set; }
    public int PriceMinorUnits { get; set; }
    public required string Currency { get; set; }
    public required string PaymentStatus { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
