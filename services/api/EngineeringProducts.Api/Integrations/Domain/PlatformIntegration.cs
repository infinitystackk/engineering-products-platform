namespace EngineeringProducts.Api.Integrations.Domain;

public sealed class PlatformIntegration
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid CredentialSecretId { get; set; }
    public required string Name { get; set; }
    public required string Provider { get; set; }
    public required string ConfigurationJson { get; set; }
    public string Status { get; set; } = "configured";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}