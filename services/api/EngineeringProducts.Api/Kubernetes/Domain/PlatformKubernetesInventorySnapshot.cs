namespace EngineeringProducts.Api.Kubernetes.Domain;

public sealed class PlatformKubernetesInventorySnapshot
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ClusterId { get; set; }
    public required string InventoryJson { get; set; }
    public int NamespaceCount { get; set; }
    public int NodeCount { get; set; }
    public int PodCount { get; set; }
    public int DeploymentCount { get; set; }
    public DateTimeOffset CapturedAtUtc { get; set; }
}
