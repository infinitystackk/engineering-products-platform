using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.DataOps.Domain;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.DataOps.Api;

public sealed record CreateDataOpsPipelineRunRequest(Guid EnvironmentId, string IdempotencyKey);
public sealed record DataOpsPipelineRunResponse(
    Guid Id, Guid PipelineVersionId, Guid EnvironmentId, string Status, int Attempts,
    long RowsRead, long RowsWritten, string QualityResultsJson, string? ResultJson,
    string? Error, DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc);

public static class DataOpsRunEndpoints
{
    public static IEndpointRouteBuilder MapDataOpsRunEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/dataops").RequireAuthorization("TenantAdmin");
        group.MapPost("/pipelines/{pipelineVersionId:guid}/runs", CreateAsync);
        group.MapGet("/pipelines/{pipelineVersionId:guid}/runs", ListAsync);
        group.MapGet("/runs/{runId:guid}", GetAsync);
        group.MapPost("/runs/{runId:guid}/cancel", CancelAsync);
        group.MapPost("/runs/{runId:guid}/retry", RetryAsync);
        return endpoints;
    }

    private static async Task<IResult> CreateAsync(
        Guid pipelineVersionId, CreateDataOpsPipelineRunRequest request,
        ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();
        var key = request.IdempotencyKey?.Trim();
        if (request.EnvironmentId == Guid.Empty || string.IsNullOrWhiteSpace(key) || key.Length is < 8 or > 128)
            return Results.ValidationProblem(new Dictionary<string, string[]> {
                ["run"] = ["An active environment and an idempotency key of 8-128 characters are required."]
            });

        var pipeline = await db.DataOpsPipelineVersions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == pipelineVersionId && x.TenantId == tenantId, token);
        if (pipeline is null) return Results.NotFound();
        var environment = await db.Environments.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == request.EnvironmentId && x.ProjectId == pipeline.ProjectId && x.Status == "active", token);
        if (environment is null)
            return Results.ValidationProblem(new Dictionary<string, string[]> {
                ["environmentId"] = ["The environment must be active and belong to the pipeline project."]
            });
        if (environment.Tier.Equals("production", StringComparison.OrdinalIgnoreCase))
            return Results.Conflict(new { error = "Production execution is blocked until the DataOps production approval workflow is connected." });

        var existing = await db.DataOpsPipelineRuns.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, token);
        if (existing is not null)
        {
            if (existing.PipelineVersionId != pipeline.Id || existing.EnvironmentId != environment.Id)
                return Results.Conflict(new { error = "The idempotency key is already bound to a different pipeline or environment." });
            return Results.Ok(ToResponse(existing));
        }

        var now = DateTimeOffset.UtcNow;
        var run = new DataOpsPipelineRun {
            Id = Guid.NewGuid(), TenantId = tenantId, ProjectId = pipeline.ProjectId,
            PipelineVersionId = pipeline.Id, EnvironmentId = environment.Id,
            IdempotencyKey = key, Status = "queued", Attempts = 0,
            CreatedBySubjectId = subjectId, CreatedAtUtc = now, NextAttemptAtUtc = now
        };
        db.DataOpsPipelineRuns.Add(run);
        db.AuditEvents.Add(new PlatformAuditEvent {
            Id = Guid.NewGuid(), TenantId = tenantId,
            ActorUserId = Guid.TryParse(subjectId, out var actorId) ? actorId : null,
            Action = "dataops.pipeline-run-queued", Target = $"{pipeline.Slug}:{pipeline.Version}/{environment.Slug}",
            Outcome = "succeeded", CreatedAtUtc = now
        });
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            var duplicate = await db.DataOpsPipelineRuns.AsNoTracking()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, token);
            if (duplicate is not null && duplicate.PipelineVersionId == pipeline.Id && duplicate.EnvironmentId == environment.Id)
                return Results.Ok(ToResponse(duplicate));
            return Results.Conflict(new { error = "The idempotency key is already in use." });
        }
        return Results.Accepted($"/api/dataops/runs/{run.Id}", ToResponse(run));
    }

    private static async Task<IResult> ListAsync(
        Guid pipelineVersionId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!await db.DataOpsPipelineVersions.AnyAsync(x => x.Id == pipelineVersionId && x.TenantId == tenantId, token))
            return Results.NotFound();
        var runs = await db.DataOpsPipelineRuns.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PipelineVersionId == pipelineVersionId)
            .OrderByDescending(x => x.CreatedAtUtc).Take(100)
            .Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(runs);
    }

    private static async Task<IResult> GetAsync(
        Guid runId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var run = await db.DataOpsPipelineRuns.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == runId && x.TenantId == tenantId, token);
        return run is null ? Results.NotFound() : Results.Ok(ToResponse(run));
    }

    private static async Task<IResult> CancelAsync(
        Guid runId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var run = await db.DataOpsPipelineRuns.SingleOrDefaultAsync(x => x.Id == runId && x.TenantId == tenantId, token);
        if (run is null) return Results.NotFound();
        if (run.Status == "queued") {
            run.Status = "cancelled";
            run.CompletedAtUtc = DateTimeOffset.UtcNow;
        }
        else if (run.Status == "running") run.Status = "cancel_requested";
        else return Results.Conflict(new { error = "Only queued or running pipeline runs can be cancelled." });
        await db.SaveChangesAsync(token);
        return Results.Ok(ToResponse(run));
    }

    private static async Task<IResult> RetryAsync(
        Guid runId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var run = await db.DataOpsPipelineRuns.SingleOrDefaultAsync(x => x.Id == runId && x.TenantId == tenantId, token);
        if (run is null) return Results.NotFound();
        if (run.Status != "failed")
            return Results.Conflict(new { error = "Only failed pipeline runs can be retried." });
        run.Status = "queued";
        run.Attempts = 0;
        run.Error = null;
        run.ResultJson = null;
        run.QualityResultsJson = "[]";
        run.RowsRead = 0;
        run.RowsWritten = 0;
        run.StartedAtUtc = null;
        run.CompletedAtUtc = null;
        run.NextAttemptAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(token);
        return Results.Accepted($"/api/dataops/runs/{run.Id}", ToResponse(run));
    }

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) =>
        Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId);

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId, out string subjectId)
    {
        subjectId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId) &&
               !string.IsNullOrWhiteSpace(subjectId);
    }

    private static DataOpsPipelineRunResponse ToResponse(DataOpsPipelineRun x) =>
        new(x.Id, x.PipelineVersionId, x.EnvironmentId, x.Status, x.Attempts, x.RowsRead,
            x.RowsWritten, x.QualityResultsJson, x.ResultJson, x.Error, x.CreatedAtUtc,
            x.StartedAtUtc, x.CompletedAtUtc);
}
