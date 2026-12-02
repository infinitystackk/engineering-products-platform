namespace EngineeringProducts.Api.Commerce.Domain;

/// <summary>A simulated Development purchase or a separately identified sandbox order.</summary>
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
    public int? SandboxListingFeeMinorUnits { get; set; }
    public int? SandboxPlatformFeeMinorUnits { get; set; }
    public string? SandboxCheckoutId { get; set; }
    public string? SandboxPaymentIntentId { get; set; }
    public string? SandboxRefundId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
