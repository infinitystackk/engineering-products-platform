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

        return endpoints;
    }
}
