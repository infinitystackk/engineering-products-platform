namespace EngineeringProducts.Api.Marketplace.Domain;

public sealed class MarketplaceDownloadAudit
{
    public Guid Id { get; set; }
    public required string BuyerSubjectId { get; set; }
    public Guid ProductReleaseId { get; set; }
    public required string Outcome { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}
