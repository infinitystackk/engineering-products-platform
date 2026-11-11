using System.Security.Claims;
using EngineeringProducts.Api.Marketplace.Application;

namespace EngineeringProducts.Api.Marketplace.Api;

public static class MarketplaceEndpoints
{
    public static IEndpointRouteBuilder MapMarketplaceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/marketplace").RequireAuthorization();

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
