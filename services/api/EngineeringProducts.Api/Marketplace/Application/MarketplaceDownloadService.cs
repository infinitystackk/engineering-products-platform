using System.Text.RegularExpressions;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Products.Storage;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Marketplace.Application;

public sealed record MarketplaceDownload(Stream Content, string FileName);
public sealed record BuyerDownloadHistoryItem(Guid Id, Guid ProductReleaseId, string Slug, string ProductName, string Version, string Outcome, DateTimeOffset OccurredAtUtc);

public sealed class MarketplaceDownloadService(
    PlatformDbContext dbContext,
    IProductArtifactStore artifactStore)
{
    public async Task<IReadOnlyList<BuyerDownloadHistoryItem>> GetHistoryAsync(string buyerSubjectId, CancellationToken token)
    {
        return await (
            from audit in dbContext.MarketplaceDownloadAudits.AsNoTracking()
            join release in dbContext.ProductReleases.AsNoTracking() on audit.ProductReleaseId equals release.Id
            join product in dbContext.Products.AsNoTracking() on release.ProductId equals product.Id
            where audit.BuyerSubjectId == buyerSubjectId
            orderby audit.OccurredAtUtc descending
            select new BuyerDownloadHistoryItem(audit.Id, release.Id, product.Slug, product.Name, release.Version, audit.Outcome, audit.OccurredAtUtc)
        ).Take(100).ToListAsync(token);
    }

    private async Task RecordDeniedAsync(Guid releaseId, string subjectId, Guid? tenantId, CancellationToken token)
    {
        var occurredAt = DateTimeOffset.UtcNow;
        if (await dbContext.ProductReleases.AsNoTracking().AnyAsync(x => x.Id == releaseId, token))
        {
            dbContext.MarketplaceDownloadAudits.Add(new MarketplaceDownloadAudit
            {
                Id = Guid.NewGuid(), BuyerSubjectId = subjectId, ProductReleaseId = releaseId,
                Outcome = "denied", OccurredAtUtc = occurredAt
            });
        }
        dbContext.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), TenantId = tenantId,
            ActorUserId = Guid.TryParse(subjectId, out var actorId) ? actorId : null,
            Action = "marketplace.download-denied", Target = releaseId.ToString(),
            Outcome = "denied", CreatedAtUtc = occurredAt
        });
        await dbContext.SaveChangesAsync(token);
    }

    public async Task<MarketplaceDownload?> OpenEntitledReleaseAsync(
        Guid releaseId,
        string buyerSubjectId,
        Guid? buyerTenantId,
        CancellationToken cancellationToken)
    {
        var authorized = await (
            from entitlement in dbContext.ProductEntitlements.AsNoTracking()
            join release in dbContext.ProductReleases.AsNoTracking() on entitlement.ProductReleaseId equals release.Id
            join product in dbContext.Products.AsNoTracking() on release.ProductId equals product.Id
            join listing in dbContext.CatalogueListings.AsNoTracking() on product.Id equals listing.ProductId
            where entitlement.ProductReleaseId == releaseId &&
                  entitlement.BuyerSubjectId == buyerSubjectId &&
                  entitlement.Status == "active" &&
                  release.Status == "published" && release.PublishedAtUtc != null &&
                  product.LifecycleStatus == "published" &&
                  listing.IsPublished && listing.SubmissionStatus == "approved" &&
                  listing.PricingModel == "free" &&
                  (listing.PriceAmount == null || listing.PriceAmount == 0) &&
                  (listing.ListingType == "official" ||
                   dbContext.VendorProfiles.Any(vendor =>
                       vendor.VendorSubjectId == listing.VendorSubjectId && vendor.IsPublic))
            select new { Entitlement = entitlement, Product = product, Release = release }
        ).FirstOrDefaultAsync(cancellationToken);

        if (authorized is null)
        {
            await RecordDeniedAsync(releaseId, buyerSubjectId, buyerTenantId, cancellationToken);
            return null;
        }

        Stream content;
        try
        {
            content = await artifactStore.OpenPrivateArtifactForValidationAsync(releaseId, cancellationToken);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            await RecordDeniedAsync(releaseId, buyerSubjectId, buyerTenantId, cancellationToken);
            return null;
        }

        try
        {
            var downloadedAt = DateTimeOffset.UtcNow;
            dbContext.MarketplaceDownloadAudits.Add(new MarketplaceDownloadAudit
            {
                Id = Guid.NewGuid(), BuyerSubjectId = buyerSubjectId,
                ProductReleaseId = releaseId, Outcome = "succeeded", OccurredAtUtc = downloadedAt
            });
            dbContext.AuditEvents.Add(new PlatformAuditEvent
            {
                Id = Guid.NewGuid(), TenantId = buyerTenantId,
                ActorUserId = Guid.TryParse(buyerSubjectId, out var actorId) ? actorId : null,
                Action = "marketplace.download-succeeded", Target = authorized.Entitlement.Id.ToString(),
                Outcome = "succeeded", CreatedAtUtc = downloadedAt
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await content.DisposeAsync();
            throw;
        }

        var fileName = Regex.Replace(
            string.Concat(authorized.Product.Slug, "-", authorized.Release.Version, ".zip"),
            "[^A-Za-z0-9._-]",
            "_");
        return new MarketplaceDownload(content, fileName);
    }
}
