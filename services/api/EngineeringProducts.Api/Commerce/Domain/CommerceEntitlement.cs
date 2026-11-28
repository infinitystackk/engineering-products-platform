namespace EngineeringProducts.Api.Commerce.Domain;

public sealed class CommerceEntitlement
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public Guid ProductReleaseId { get; set; }
    public Guid PurchaseId { get; set; }
    public DateTimeOffset GrantedAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
}
