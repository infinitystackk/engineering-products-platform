namespace EngineeringProducts.Api.Kubernetes.Domain;

public sealed class PlatformKubernetesInventorySnapshot
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ClusterId { get; set; }
    public required string InventoryJson { get; set; }
    public DateTimeOffset CapturedAtUtc { get; set; }
}
