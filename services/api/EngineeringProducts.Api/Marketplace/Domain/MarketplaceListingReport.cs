namespace EngineeringProducts.Api.Marketplace.Domain;

public sealed class MarketplaceListingReport
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public required string ReporterSubjectId { get; set; }
    public required string Category { get; set; }
    public required string Details { get; set; }
    public required string Status { get; set; }
    public string? ResolutionNote { get; set; }
    public string? ResolvedBySubjectId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
}
