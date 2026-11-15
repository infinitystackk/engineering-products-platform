using System.Security.Claims;
using EngineeringProducts.Api.Marketplace.Application;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Marketplace.Domain;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Marketplace.Api;

public sealed record MarketplaceListingReportRequest(string Category, string Details);

public static class MarketplaceEndpoints
{
    public static IEndpointRouteBuilder MapMarketplaceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/marketplace").RequireAuthorization();

        group.MapPost("/products/{slug}/reports", async (
            string slug, MarketplaceListingReportRequest request, ClaimsPrincipal principal,
            PlatformDbContext db, CancellationToken cancellationToken) =>
        {
            var subject = principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(subject)) return Results.Unauthorized();
            var category = request.Category?.Trim().ToLowerInvariant();
            var details = request.Details?.Trim();
            if (category is not ("security" or "infringement" or "misleading" or "privacy" or "other") ||
                string.IsNullOrWhiteSpace(details) || details.Length > 2000)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["report"] = ["Choose a supported category and provide details of at most 2000 characters."] });

            var product = await db.Products.AsNoTracking()
                .Join(db.CatalogueListings.AsNoTracking(), p => p.Id, l => l.ProductId, (p, l) => new { p, l })
                .SingleOrDefaultAsync(x => x.p.Slug == slug && x.l.IsPublished && x.l.SubmissionStatus == "approved" &&
                    x.l.PricingModel == "free" && (x.l.PriceAmount == null || x.l.PriceAmount == 0), cancellationToken);
            if (product is null) return Results.NotFound();
            if (await db.MarketplaceListingReports.AnyAsync(x => x.ProductId == product.p.Id &&
                x.ReporterSubjectId == subject && x.Status == "pending", cancellationToken))
                return Results.Conflict(new { error = "You already have a pending report for this listing." });

            var report = new MarketplaceListingReport
            {
                Id = Guid.NewGuid(), ProductId = product.p.Id, ReporterSubjectId = subject,
                Category = category!, Details = details!, Status = "pending", CreatedAtUtc = DateTimeOffset.UtcNow
            };
            db.MarketplaceListingReports.Add(report);
            db.AuditEvents.Add(new PlatformAuditEvent
            {
                Id = Guid.NewGuid(), ActorUserId = Guid.TryParse(subject, out var actorId) ? actorId : null,
                Action = "marketplace.listing-reported", Target = product.p.Id.ToString("N"),
                Outcome = "succeeded", CreatedAtUtc = report.CreatedAtUtc
            });
            await db.SaveChangesAsync(cancellationToken);
            return Results.Created($"/api/marketplace/reports/{report.Id}", new { report.Id, report.Status, report.CreatedAtUtc });
        }).WithName("ReportMarketplaceListing");

        group.MapPost("/products/{slug}/acquire", async (
            string slug,
            ClaimsPrincipal principal,
            FreeAcquisitionService service,
            CancellationToken cancellationToken) =>
        {
            var subject = principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(subject))
                return Results.Unauthorized();

            var tenantId = Guid.TryParse(principal.FindFirstValue("tenant_id"), out var parsedTenantId)
                ? parsedTenantId
                : (Guid?)null;
            var result = await service.AcquireAsync(slug, subject, tenantId, cancellationToken);
            if (result.NotFound)
                return Results.NotFound(new { error = "This free listing or published release is not available." });
            if (result.Conflict || result.Value is null)
                return Results.Conflict(new { error = "This entitlement is not available for acquisition." });

            return result.Value.AlreadyAcquired
                ? Results.Ok(result.Value)
                : Results.Created($"/api/marketplace/library/{result.Value.EntitlementId}", result.Value);
        })
        .WithName("AcquireFreeMarketplaceProduct");

        group.MapGet("/library", async (
            ClaimsPrincipal principal,
            FreeAcquisitionService service,
            CancellationToken cancellationToken) =>
        {
            var subject = principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(subject))
                return Results.Unauthorized();

            return Results.Ok(await service.GetLibraryAsync(subject, cancellationToken));
        })
        .WithName("GetBuyerLibrary");

        group.MapGet("/download-history", async (
            ClaimsPrincipal principal,
            MarketplaceDownloadService downloads,
            CancellationToken cancellationToken) =>
        {
            var subject = principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(subject))
                return Results.Unauthorized();

            return Results.Ok(await downloads.GetHistoryAsync(subject, cancellationToken));
        })
        .WithName("GetMarketplaceDownloadHistory");

        group.MapGet("/releases/{releaseId:guid}/download", async (
            Guid releaseId,
            ClaimsPrincipal principal,
            MarketplaceDownloadService downloads,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var subject = principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(subject))
                return Results.Unauthorized();

            var tenantId = Guid.TryParse(principal.FindFirstValue("tenant_id"), out var parsedTenantId)
                ? parsedTenantId
                : (Guid?)null;
            var download = await downloads.OpenEntitledReleaseAsync(
                releaseId, subject, tenantId, cancellationToken);
            if (download is null)
                return Results.NotFound();

            httpContext.Response.Headers.CacheControl = "private, no-store";
            httpContext.Response.Headers.Pragma = "no-cache";
            return Results.File(download.Content, "application/zip", download.FileName, enableRangeProcessing: false);
        })
        .WithName("DownloadEntitledMarketplaceRelease");

        return endpoints;
    }
}
