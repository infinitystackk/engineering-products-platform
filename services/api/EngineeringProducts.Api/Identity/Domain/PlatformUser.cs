namespace EngineeringProducts.Api.Identity.Domain;

public sealed class PlatformUser
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Email { get; set; }
    public required string NormalizedEmail { get; set; }
    public required string DisplayName { get; set; }
    public required string PasswordHash { get; set; }
    public required string TenantRole { get; set; }
    public bool IsSuspended { get; set; }
    public bool IsVendor { get; set; }
    public bool IsVendorSuspended { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public PlatformTenant? Tenant { get; set; }
}
