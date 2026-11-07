using System.Security.Claims;
using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Notifications.Api;

public sealed record NotificationResponse(Guid Id, string Title, string Message, bool IsRead, DateTimeOffset CreatedAtUtc, DateTimeOffset? ReadAtUtc);

public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/notifications").RequireAuthorization();
        group.MapGet("/", ListAsync);
        group.MapPost("/{notificationId:guid}/read", MarkReadAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subject)) return Results.Unauthorized();
        var items = await db.Notifications.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.RecipientSubjectId == subject)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(100)
            .Select(x => new NotificationResponse(x.Id, x.Title, x.Message, x.IsRead, x.CreatedAtUtc, x.ReadAtUtc))
            .ToListAsync(token);
        return Results.Ok(items);
    }

    private static async Task<IResult> MarkReadAsync(Guid notificationId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subject)) return Results.Unauthorized();
        var item = await db.Notifications.SingleOrDefaultAsync(x =>
            x.Id == notificationId && x.TenantId == tenantId && x.RecipientSubjectId == subject, token);
        if (item is null) return Results.NotFound();
        if (!item.IsRead)
        {
            item.IsRead = true;
            item.ReadAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(token);
        }
        return Results.NoContent();
    }

    private static bool TryContext(ClaimsPrincipal principal, out Guid tenantId, out string subject)
    {
        subject = principal.FindFirstValue("sub") ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue("tenant_id"), out tenantId) && !string.IsNullOrWhiteSpace(subject);
    }
}