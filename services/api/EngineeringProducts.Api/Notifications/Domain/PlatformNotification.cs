namespace EngineeringProducts.Api.Notifications.Domain;

public sealed class PlatformNotification
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string RecipientSubjectId { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ReadAtUtc { get; set; }
}