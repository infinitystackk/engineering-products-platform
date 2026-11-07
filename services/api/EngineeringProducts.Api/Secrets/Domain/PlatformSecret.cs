namespace EngineeringProducts.Api.Secrets.Domain;

public sealed class PlatformSecret
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Name { get; set; }
    public required string Ciphertext { get; set; }
    public required string Nonce { get; set; }
    public required string AuthenticationTag { get; set; }
    public int KeyVersion { get; set; } = 1;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}