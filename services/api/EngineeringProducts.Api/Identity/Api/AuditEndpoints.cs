using System.Security.Claims;
using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Identity.Api;

public sealed record AuditEventResponse(Guid Id, Guid? ActorUserId, string Action, string Target, string Outcome, DateTimeOffset CreatedAtUtc);

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/audit", ListAsync)
            .RequireAuthorization(policy => policy.RequireRole("tenant-admin"));
        return endpoints;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, PlatformDbContext db,
        string? action, DateTimeOffset? since, int? limit, CancellationToken token)
    {
        if (!Guid.TryParse(principal.FindFirstValue("tenant_id"), out var tenantId))
            return Results.Unauthorized();
        var take = Math.Clamp(limit ?? 100, 1, 500);
        var query = db.AuditEvents.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(x => x.Action == action);
        if (since.HasValue)
            query = query.Where(x => x.CreatedAtUtc >= since.Value);
        var rows = await query.OrderByDescending(x => x.CreatedAtUtc).Take(take)
            .Select(x => new AuditEventResponse(x.Id, x.ActorUserId, x.Action, x.Target, x.Outcome, x.CreatedAtUtc))
            .ToListAsync(token);
        return Results.Ok(rows);
    }
}