using System.Text.Json;
using EngineeringProducts.Api.Catalogue.Contracts;
using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Catalogue.Application;

public sealed class CatalogueQueryService(PlatformDbContext dbContext)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<CatalogueProductResponse>> GetPublishedProductsAsync(
        string? category,
        string? queryText,
        string? tag,
        string? platform,
        string? license,
        string? sort,
        CancellationToken cancellationToken)
    {
        var query =
            from listing in dbContext.CatalogueListings.AsNoTracking()
            join product in dbContext.Products.AsNoTracking() on listing.ProductId equals product.Id
            from release in dbContext.ProductReleases.AsNoTracking()
                .Where(item => item.ProductId == product.Id && item.Status == "published" && item.PublishedAtUtc != null)
                .OrderByDescending(item => item.PublishedAtUtc).Take(1)
            where listing.IsPublished && listing.SubmissionStatus == "approved" && product.LifecycleStatus == "published" &&
                  listing.PricingModel == "free" && (listing.PriceAmount == null || listing.PriceAmount == 0) &&
                  (listing.ListingType == "official" || dbContext.VendorProfiles.Any(vendor => vendor.VendorSubjectId == listing.VendorSubjectId && vendor.IsPublic))
            select new { listing, product, release };

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(x => x.listing.Category == category.Trim());
        if (!string.IsNullOrWhiteSpace(queryText))
        {
            var term = queryText.Trim();
            if (term.Length > 120) return [];
            query = query.Where(x => x.product.Name.Contains(term) || x.product.Description.Contains(term) || x.listing.Summary.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(tag))
        {
            var term = tag.Trim();
            if (term.Length > 80) return [];
            query = query.Where(x => x.listing.TagsJson.Contains("\"" + term + "\""));
        }
        if (!string.IsNullOrWhiteSpace(platform))
        {
            var term = platform.Trim();
            if (term.Length > 80) return [];
            query = query.Where(x => x.listing.SupportedPlatformsJson.Contains("\"" + term + "\""));
        }
        if (!string.IsNullOrWhiteSpace(license))
        {
            var term = license.Trim();
            if (term.Length > 120) return [];
            query = query.Where(x => x.listing.LicenseName == term);
        }

        query = (sort ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "name" => query.OrderBy(x => x.product.Name),
            "newest" => query.OrderByDescending(x => x.release.PublishedAtUtc),
            "price-low" => query.OrderBy(x => x.listing.PriceAmount ?? 0).ThenBy(x => x.product.Name),
            "price-high" => query.OrderByDescending(x => x.listing.PriceAmount ?? 0).ThenBy(x => x.product.Name),
            _ => query.OrderBy(x => x.listing.SortOrder).ThenBy(x => x.product.Name)
        };

        var rows = await query.Take(250).ToListAsync(cancellationToken);
        var vendorIds = rows.Select(x => x.listing.VendorSubjectId).Where(x => x != null).Distinct().ToArray();
        var vendors = await dbContext.VendorProfiles.AsNoTracking()
            .Where(x => x.IsPublic && vendorIds.Contains(x.VendorSubjectId))
            .ToDictionaryAsync(x => x.VendorSubjectId, cancellationToken);

        return rows.Select(x =>
        {
            vendors.TryGetValue(x.listing.VendorSubjectId ?? string.Empty, out var vendor);
            return new CatalogueProductResponse(
                x.product.Slug, x.product.Name, x.product.Description, x.listing.Summary, x.listing.Category,
                x.release.Version, x.release.PublishedAtUtc!.Value, x.release.Id, x.release.ArtifactSha256,
                x.release.ArtifactBytes, x.release.Status, ReadList(x.release.ValidationEvidenceJson), "not-run", x.listing.ListingType,
                ReadList(x.listing.TagsJson), ReadList(x.listing.ScreenshotsJson), ReadList(x.listing.DocumentationUrlsJson),
                ReadList(x.listing.SupportedPlatformsJson), ReadList(x.listing.DependenciesJson),
                ReadList(x.listing.PrerequisitesJson), ReadList(x.listing.CompatibilityJson), ReadList(x.listing.EvidenceUrlsJson),
                ReadList(x.listing.RequiredPermissionsJson), ReadList(x.listing.ThirdPartyDependenciesJson),
                ReadList(x.listing.DeliverablesJson), ReadList(x.listing.ExclusionsJson),
                x.listing.SupportPolicy, x.listing.TestScope, x.listing.RequiredCosts, x.listing.RollbackSteps, x.listing.RiskClassification,
                x.listing.SellerRightsConfirmed, x.listing.ContentSafetyConfirmed,
                x.listing.PricingModel, x.listing.PriceAmount, x.listing.Currency, x.listing.LicenseName,
                x.listing.LicenseTermsUrl, x.listing.ReleaseNotes, vendor?.Slug, vendor?.BusinessName);
        }).ToArray();
    }

    public async Task<CatalogueProductResponse?> GetPublishedProductAsync(string slug, CancellationToken cancellationToken)
    {
        var row = await (
            from listing in dbContext.CatalogueListings.AsNoTracking()
            join product in dbContext.Products.AsNoTracking() on listing.ProductId equals product.Id
            join release in dbContext.ProductReleases.AsNoTracking() on product.Id equals release.ProductId
            where listing.IsPublished && listing.SubmissionStatus == "approved" && product.LifecycleStatus == "published" &&
                  listing.PricingModel == "free" && (listing.PriceAmount == null || listing.PriceAmount == 0) &&
                  (listing.ListingType == "official" || dbContext.VendorProfiles.Any(vendorProfile => vendorProfile.VendorSubjectId == listing.VendorSubjectId && vendorProfile.IsPublic)) &&
                  product.Slug == slug && release.Status == "published" && release.PublishedAtUtc != null
            orderby release.PublishedAtUtc descending
            select new { listing, product, release }
        ).FirstOrDefaultAsync(cancellationToken);
        if (row is null) return null;
        var vendor = row.listing.VendorSubjectId is null ? null : await dbContext.VendorProfiles.AsNoTracking()
            .SingleOrDefaultAsync(x => x.VendorSubjectId == row.listing.VendorSubjectId && x.IsPublic, cancellationToken);
        return new CatalogueProductResponse(
            row.product.Slug, row.product.Name, row.product.Description, row.listing.Summary, row.listing.Category,
            row.release.Version, row.release.PublishedAtUtc!.Value, row.release.Id, row.release.ArtifactSha256,
            row.release.ArtifactBytes, row.release.Status, ReadList(row.release.ValidationEvidenceJson), "not-run", row.listing.ListingType,
            ReadList(row.listing.TagsJson), ReadList(row.listing.ScreenshotsJson), ReadList(row.listing.DocumentationUrlsJson),
            ReadList(row.listing.SupportedPlatformsJson), ReadList(row.listing.DependenciesJson),
            ReadList(row.listing.PrerequisitesJson), ReadList(row.listing.CompatibilityJson), ReadList(row.listing.EvidenceUrlsJson),
            ReadList(row.listing.RequiredPermissionsJson), ReadList(row.listing.ThirdPartyDependenciesJson),
            ReadList(row.listing.DeliverablesJson), ReadList(row.listing.ExclusionsJson),
            row.listing.SupportPolicy, row.listing.TestScope, row.listing.RequiredCosts, row.listing.RollbackSteps, row.listing.RiskClassification,
            row.listing.SellerRightsConfirmed, row.listing.ContentSafetyConfirmed,
            row.listing.PricingModel, row.listing.PriceAmount, row.listing.Currency, row.listing.LicenseName,
            row.listing.LicenseTermsUrl, row.listing.ReleaseNotes, vendor?.Slug, vendor?.BusinessName);
    }

    private static string[] ReadList(string json)
    {
        try { return JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }
}
