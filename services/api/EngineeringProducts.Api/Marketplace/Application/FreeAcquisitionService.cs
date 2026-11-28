using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Marketplace.Domain;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Marketplace.Application;

public sealed record FreeAcquisitionResponse(
    Guid EntitlementId, Guid ProductReleaseId, string Slug, string ProductName,
    string Version, DateTimeOffset AcquiredAtUtc, string Status, bool AlreadyAcquired);

public sealed record BuyerLibraryItemResponse(
    Guid EntitlementId, Guid ProductReleaseId, string Slug, string ProductName,
    string Version, DateTimeOffset AcquiredAtUtc, string Status);

public sealed record FreeAcquisitionResult(
    FreeAcquisitionResponse? Value, bool NotFound = false, bool Conflict = false);

public sealed class FreeAcquisitionService(PlatformDbContext dbContext)
{
    public async Task<FreeAcquisitionResult> AcquireAsync(
        string slug, string buyerSubjectId, Guid? buyerTenantId, CancellationToken cancellationToken)
    {
        var product = await (
            from listing in dbContext.CatalogueListings.AsNoTracking()
            join productRecord in dbContext.Products.AsNoTracking() on listing.ProductId equals productRecord.Id
            join release in dbContext.ProductReleases.AsNoTracking() on productRecord.Id equals release.ProductId
            where productRecord.Slug == slug &&
                  productRecord.LifecycleStatus == "published" &&
                  listing.IsPublished && listing.SubmissionStatus == "approved" &&
                  listing.PricingModel == "free" &&
                  (listing.PriceAmount == null || listing.PriceAmount == 0) &&
                  release.Status == "published" && release.PublishedAtUtc != null &&
                  (listing.ListingType == "official" ||
                   dbContext.VendorProfiles.Any(vendor =>
                       vendor.VendorSubjectId == listing.VendorSubjectId && vendor.IsPublic))
            orderby release.PublishedAtUtc descending
            select new { Product = productRecord, Release = release }
        ).FirstOrDefaultAsync(cancellationToken);

        if (product is null)
        {
            dbContext.AuditEvents.Add(new PlatformAuditEvent
            {
                Id = Guid.NewGuid(), TenantId = buyerTenantId,
                ActorUserId = Guid.TryParse(buyerSubjectId, out var deniedActorId) ? deniedActorId : null,
                Action = "marketplace.free-acquisition-denied", Target = slug,
                Outcome = "denied", CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await dbContext.SaveChangesAsync(cancellationToken);
            return new(null, NotFound: true);
        }

        var existing = await dbContext.ProductEntitlements.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.BuyerSubjectId == buyerSubjectId &&
                x.ProductReleaseId == product.Release.Id, cancellationToken);

        if (existing is not null)
        {
            if (existing.Status != "active")
                return new(null, Conflict: true);

            return new(new FreeAcquisitionResponse(
                existing.Id, product.Release.Id, product.Product.Slug, product.Product.Name,
                product.Release.Version, existing.AcquiredAtUtc, existing.Status, AlreadyAcquired: true));
        }

        var now = DateTimeOffset.UtcNow;
        var entitlement = new ProductEntitlement
        {
            Id = Guid.NewGuid(),
            BuyerSubjectId = buyerSubjectId,
            ProductReleaseId = product.Release.Id,
            Status = "active",
            AcquiredAtUtc = now
        };
        dbContext.ProductEntitlements.Add(entitlement);
        dbContext.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(),
            TenantId = buyerTenantId,
            ActorUserId = Guid.TryParse(buyerSubjectId, out var actorId) ? actorId : null,
            Action = "marketplace.free-acquired",
            Target = product.Release.Id.ToString(),
            Outcome = "succeeded",
            CreatedAtUtc = now
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(entitlement).State = EntityState.Detached;
            var concurrent = await dbContext.ProductEntitlements.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.BuyerSubjectId == buyerSubjectId &&
                    x.ProductReleaseId == product.Release.Id, cancellationToken);
            if (concurrent is null || concurrent.Status != "active")
                return new(null, Conflict: true);

            return new(new FreeAcquisitionResponse(
                concurrent.Id, product.Release.Id, product.Product.Slug, product.Product.Name,
                product.Release.Version, concurrent.AcquiredAtUtc, concurrent.Status, AlreadyAcquired: true));
        }

        return new(new FreeAcquisitionResponse(
            entitlement.Id, product.Release.Id, product.Product.Slug, product.Product.Name,
            product.Release.Version, entitlement.AcquiredAtUtc, entitlement.Status, AlreadyAcquired: false));
    }

    public async Task<IReadOnlyList<BuyerLibraryItemResponse>> GetLibraryAsync(
        string buyerSubjectId, CancellationToken cancellationToken)
    {
        return await (
            from entitlement in dbContext.ProductEntitlements.AsNoTracking()
            join release in dbContext.ProductReleases.AsNoTracking() on entitlement.ProductReleaseId equals release.Id
            join product in dbContext.Products.AsNoTracking() on release.ProductId equals product.Id
            where entitlement.BuyerSubjectId == buyerSubjectId
            orderby entitlement.AcquiredAtUtc descending
            select new BuyerLibraryItemResponse(
                entitlement.Id, release.Id, product.Slug, product.Name, release.Version,
                entitlement.AcquiredAtUtc, entitlement.Status)
        ).ToListAsync(cancellationToken);
    }
}
