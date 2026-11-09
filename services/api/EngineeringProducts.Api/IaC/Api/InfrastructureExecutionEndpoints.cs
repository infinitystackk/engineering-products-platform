using System.Security.Claims;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.IaC.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.IaC.Api;

public sealed record InfrastructureExecutionJobResponse(
    Guid Id, Guid WorkspaceId, string Operation, string Status, int Attempts,
    string? ResultJson, string? Error, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc);

public static class InfrastructureExecutionEndpoints
{
    public static IEndpointRouteBuilder MapInfrastructureExecutionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/iac/workspaces/{workspaceId:guid}/jobs")
            .RequireAuthorization("TenantAdmin");

        group.MapGet("", ListAsync).WithName("ListInfrastructureExecutionJobs");
        group.MapPost("validate", ValidateAsync).WithName("QueueInfrastructureValidation");
        group.MapGet("/{jobId:guid}", GetAsync).WithName("GetInfrastructureExecutionJob");
        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        Guid workspaceId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var exists = await db.InfrastructureWorkspaces.AnyAsync(
            x => x.Id == workspaceId && x.TenantId == tenantId && x.Status == "active", token);
        if (!exists) return Results.NotFound();

        var jobs = await db.InfrastructureExecutionJobs.AsNoTracking()
            .Where(x => x.WorkspaceId == workspaceId && x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(50)
            .Select(x => new InfrastructureExecutionJobResponse(
                x.Id, x.WorkspaceId, x.Operation, x.Status, x.Attempts,
                x.ResultJson, x.Error, x.CreatedAtUtc, x.StartedAtUtc, x.CompletedAtUtc))
            .ToListAsync(token);
        return Results.Ok(jobs);
    }

    private static async Task<IResult> ValidateAsync(
        Guid workspaceId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();

        var workspace = await db.InfrastructureWorkspaces.SingleOrDefaultAsync(
            x => x.Id == workspaceId && x.TenantId == tenantId && x.Status == "active", token);
        if (workspace is null) return Results.NotFound();

        var activeJob = await db.InfrastructureExecutionJobs.AsNoTracking().FirstOrDefaultAsync(
            x => x.WorkspaceId == workspaceId && x.TenantId == tenantId &&
                 x.Operation == "validate" && (x.Status == "pending" || x.Status == "running"), token);
        if (activeJob is not null)
            return Results.Conflict(new { error = "A validation job is already queued or running.", jobId = activeJob.Id });

        var generated = InfrastructureConfigurationGenerator.Generate(workspace.ConfigurationJson);
        if (!generated.IsValid || generated.Package is null)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["configuration"] = generated.Errors.ToArray()
            });

        var job = new InfrastructureExecutionJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            WorkspaceId = workspaceId,
            Operation = "validate",
            Status = "pending",
            InputJson = JsonSerializer.Serialize(new
            {
                packageBase64 = generated.Package.PackageBase64,
                packageSha256 = generated.Package.PackageSha256,
                provider = workspace.Provider,
                environment = workspace.Environment
            }),
            Attempts = 0,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        db.InfrastructureExecutionJobs.Add(job);
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ActorUserId = Guid.TryParse(subjectId, out var actorId) ? actorId : null,
            Action = "iac.validation-queued",
            Target = job.Id.ToString(),
            Outcome = "succeeded",
            CreatedAtUtc = job.CreatedAtUtc
        });
        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { error = "A validation job is already queued or running for this workspace." });
        }

        return Results.Accepted(
            $"/api/iac/workspaces/{workspaceId}/jobs/{job.Id}",
            ToResponse(job));
    }

    private static async Task<IResult> GetAsync(
        Guid workspaceId, Guid jobId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var job = await db.InfrastructureExecutionJobs.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == jobId && x.WorkspaceId == workspaceId && x.TenantId == tenantId, token);
        return job is null ? Results.NotFound() : Results.Ok(ToResponse(job));
    }

    private static InfrastructureExecutionJobResponse ToResponse(InfrastructureExecutionJob job) =>
        new(job.Id, job.WorkspaceId, job.Operation, job.Status, job.Attempts,
            job.ResultJson, job.Error, job.CreatedAtUtc, job.StartedAtUtc, job.CompletedAtUtc);

    private static bool TryContext(ClaimsPrincipal principal, out Guid tenantId, out string subjectId)
    {
        subjectId = principal.FindFirstValue("sub") ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue("tenant_id"), out tenantId) &&
               !string.IsNullOrWhiteSpace(subjectId);
    }
}
