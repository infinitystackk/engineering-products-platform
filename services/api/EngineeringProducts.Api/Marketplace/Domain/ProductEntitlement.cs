namespace EngineeringProducts.Api.Marketplace.Domain;

public sealed class ProductEntitlement
{
    public Guid Id { get; set; }
    public required string BuyerSubjectId { get; set; }
    public Guid ProductReleaseId { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset AcquiredAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }
}
