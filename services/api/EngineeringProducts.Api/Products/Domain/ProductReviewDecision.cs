namespace EngineeringProducts.Api.Products.Domain;

public sealed class ProductReviewDecision
{
    public Guid Id { get; set; }
    public Guid ProductReleaseId { get; set; }
    public Guid ReviewerUserId { get; set; }
    public required string Action { get; set; }
    public required string Comment { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
