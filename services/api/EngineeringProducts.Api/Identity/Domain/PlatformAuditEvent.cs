namespace EngineeringProducts.Api.Identity.Domain;

public sealed class PlatformAuditEvent
{
    public Guid Id { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? ActorUserId { get; set; }
    public required string Action { get; set; }
    public required string Target { get; set; }
    public required string Outcome { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
