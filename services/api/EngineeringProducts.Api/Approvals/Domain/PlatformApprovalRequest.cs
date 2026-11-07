namespace EngineeringProducts.Api.Approvals.Domain;

public sealed class PlatformApprovalRequest
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string RequestedBySubjectId { get; set; }
    public required string RequiredRole { get; set; }
    public required string Action { get; set; }
    public required string Resource { get; set; }
    public required string Reason { get; set; }
    public required string Status { get; set; }
    public string? DecidedBySubjectId { get; set; }
    public string? DecisionReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
}