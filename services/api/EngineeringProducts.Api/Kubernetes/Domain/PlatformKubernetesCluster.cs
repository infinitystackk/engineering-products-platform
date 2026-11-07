namespace EngineeringProducts.Api.Kubernetes.Domain;

public sealed class PlatformKubernetesCluster
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid CredentialSecretId { get; set; }
    public required string Name { get; set; }
    public required string Endpoint { get; set; }
    public string Status { get; set; } = "configured";
    public string? KubernetesVersion { get; set; }
    public DateTimeOffset? LastConnectedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
