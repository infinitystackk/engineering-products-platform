namespace EngineeringProducts.Api.Catalogue.Domain;

/// <summary>
/// Public-facing listing metadata. ProductId is a stable registry identifier;
/// the Catalogue module intentionally owns no cross-schema EF relationship.
/// </summary>
public sealed class CatalogueListing
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public required string Category { get; set; }
    public required string Summary { get; set; }
    public bool IsPublished { get; set; }
    public string ListingType { get; set; } = "official";
    public string SubmissionStatus { get; set; } = "approved";
    public string? VendorSubjectId { get; set; }
    public string TagsJson { get; set; } = "[]";
    public string ScreenshotsJson { get; set; } = "[]";
    public string DocumentationUrlsJson { get; set; } = "[]";
    public string SupportedPlatformsJson { get; set; } = "[]";
    public string DependenciesJson { get; set; } = "[]";
    public string PricingModel { get; set; } = "free";
    public decimal? PriceAmount { get; set; }
    public string Currency { get; set; } = "USD";
    public string LicenseName { get; set; } = "Not specified";
    public string? LicenseTermsUrl { get; set; }
    public string ReleaseNotes { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
