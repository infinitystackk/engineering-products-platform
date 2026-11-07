using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Identity.Api;

public sealed record AdminOperationsSummary(
    string ApiStatus,
    string DatabaseStatus,
    int PendingJobs,
    int RunningJobs,
    int FailedJobs,
    int ConfiguredIntegrations,
    int StoredArtifacts,
    string BackupStatus,
    DateTimeOffset GeneratedAtUtc);

public sealed record AdminJobResponse(
    Guid Id,
    Guid TenantId,
    Guid WorkflowDefinitionId,
    string Status,
    int Attempts,
    string? Error,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public sealed record AdminIntegrationResponse(
    Guid Id,
    Guid TenantId,
    string Name,
    string Provider,
    string Status,
    bool CredentialReferencePresent,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public static class AdminOperationsEndpoints
{
    public static IEndpointRouteBuilder MapAdminOperationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin/operations").RequireAuthorization("PlatformAdmin");
        group.MapGet("/", SummaryAsync);
        group.MapGet("/jobs", JobsAsync);
        group.MapGet("/integrations", IntegrationsAsync);
        return endpoints;
    }

    private static bool CanInspect(Microsoft.AspNetCore.Http.HttpContext context) =>
        AdminEndpoints.HasAnyRole(context.User, "support-admin", "platform-admin", "super-admin");

    private static async Task<IResult> SummaryAsync(
        Microsoft.AspNetCore.Http.HttpContext context,
        PlatformDbContext db,
        CancellationToken token)
    {
        if (!CanInspect(context)) return Results.Forbid();

        var databaseStatus = "unavailable";
        try
        {
            databaseStatus = await db.Database.CanConnectAsync(token) ? "connected" : "unavailable";
        }
        catch
        {
            // Do not expose connection strings or provider exception details to the admin UI.
        }

        var statuses = await db.Jobs.AsNoTracking()
            .GroupBy(x => x.Status)
            .Select(x => new { Status = x.Key, Count = x.Count() })
            .ToListAsync(token);
        int Count(string status) => statuses.Where(x => x.Status == status).Select(x => x.Count).FirstOrDefault();

        return Results.Ok(new AdminOperationsSummary(
            "running",
            databaseStatus,
            Count("pending"),
            Count("running"),
            Count("failed"),
            await db.Integrations.CountAsync(token),
            await db.Artifacts.CountAsync(token),
            "unknown",
            DateTimeOffset.UtcNow));
    }

    private static async Task<IResult> JobsAsync(
        Microsoft.AspNetCore.Http.HttpContext context,
        PlatformDbContext db,
        string? status,
        int? limit,
        CancellationToken token)
    {
        if (!CanInspect(context)) return Results.Forbid();
        var query = db.Jobs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToLowerInvariant();
            if (normalized is not ("pending" or "running" or "succeeded" or "failed" or "cancelled"))
                return Results.BadRequest(new { error = "Unsupported job status filter." });
            query = query.Where(x => x.Status == normalized);
        }

        var rows = await query.OrderByDescending(x => x.CreatedAtUtc)
            .Take(Math.Clamp(limit ?? 100, 1, 250))
            .Select(x => new AdminJobResponse(
                x.Id, x.TenantId, x.WorkflowDefinitionId, x.Status, x.Attempts,
                x.Error == null ? null : x.Error.Length > 500 ? x.Error[..500] : x.Error,
                x.CreatedAtUtc, x.StartedAtUtc, x.CompletedAtUtc))
            .ToListAsync(token);
        return Results.Ok(rows);
    }

    private static async Task<IResult> IntegrationsAsync(
        Microsoft.AspNetCore.Http.HttpContext context,
        PlatformDbContext db,
        int? limit,
        CancellationToken token)
    {
        if (!CanInspect(context)) return Results.Forbid();
        var rows = await db.Integrations.AsNoTracking()
            .OrderBy(x => x.Provider).ThenBy(x => x.Name)
            .Take(Math.Clamp(limit ?? 100, 1, 250))
            .Select(x => new AdminIntegrationResponse(
                x.Id, x.TenantId, x.Name, x.Provider, x.Status,
                x.CredentialSecretId != Guid.Empty, x.CreatedAtUtc, x.UpdatedAtUtc))
            .ToListAsync(token);
        return Results.Ok(rows);
    }
}
