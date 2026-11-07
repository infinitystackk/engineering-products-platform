using System.Security.Claims;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Jobs.Application;
using EngineeringProducts.Api.Jobs.Domain;
using EngineeringProducts.Api.Workflows.Application;
using EngineeringProducts.Api.Workflows.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Workflows.Api;

public sealed record CreateWorkflowRequest(string Name, JsonElement Definition);
public sealed record WorkflowResponse(Guid Id, string Name, int Version, string DefinitionJson, DateTimeOffset CreatedAtUtc);
public sealed record JobResponse(Guid Id, Guid WorkflowDefinitionId, string Status, int Attempts, string? ResultJson, string? Error, DateTimeOffset CreatedAtUtc, DateTimeOffset? CompletedAtUtc);

public static class WorkflowEndpoints
{
    public static IEndpointRouteBuilder MapWorkflowEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var workflows = endpoints.MapGroup("/api/workflows")
            .RequireAuthorization(policy => policy.RequireRole("tenant-admin"));
        workflows.MapGet("/", ListAsync);
        workflows.MapPost("/", CreateAsync);
        workflows.MapPost("/{workflowId:guid}/runs", RunAsync);
        endpoints.MapGet("/api/jobs/{jobId:guid}", GetJobAsync)
            .RequireAuthorization(policy => policy.RequireRole("tenant-admin"));
        return endpoints;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var items = await db.Workflows.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Name).ThenByDescending(x => x.Version)
            .Select(x => new WorkflowResponse(x.Id, x.Name, x.Version, x.DefinitionJson, x.CreatedAtUtc))
            .ToListAsync(token);
        return Results.Ok(items);
    }

    private static async Task<IResult> CreateAsync(CreateWorkflowRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subject)) return Results.Unauthorized();
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Workflow name is required and must not exceed 120 characters."] });
        if (request.Definition.ValueKind != JsonValueKind.Object)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["definition"] = ["Workflow definition must be a JSON object."] });
        var definitionJson = request.Definition.GetRawText();
        if (definitionJson.Length > 65536)
            return Results.BadRequest(new { error = "Workflow definition exceeds 64 KiB." });
        var validation = WorkflowDefinitionValidator.Validate(definitionJson);
        if (!validation.IsValid) return Results.ValidationProblem(new Dictionary<string, string[]> { ["definition"] = validation.Errors.ToArray() });
        var version = (await db.Workflows.Where(x => x.TenantId == tenantId && x.Name == name)
            .Select(x => (int?)x.Version).MaxAsync(token) ?? 0) + 1;
        var workflow = new PlatformWorkflowDefinition
        {
            Id = Guid.NewGuid(), TenantId = tenantId, Name = name, Version = version,
            DefinitionJson = definitionJson, CreatedBySubjectId = subject, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.Workflows.Add(workflow);
        await db.SaveChangesAsync(token);
        return Results.Created($"/api/workflows/{workflow.Id}",
            new WorkflowResponse(workflow.Id, workflow.Name, workflow.Version, workflow.DefinitionJson, workflow.CreatedAtUtc));
    }

    private static async Task<IResult> RunAsync(Guid workflowId, ClaimsPrincipal principal, PlatformDbContext db, IPlatformJobQueue queue, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var workflow = await db.Workflows.SingleOrDefaultAsync(x => x.Id == workflowId && x.TenantId == tenantId, token);
        if (workflow is null) return Results.NotFound();
        var job = new PlatformJob
        {
            Id = Guid.NewGuid(), TenantId = tenantId, WorkflowDefinitionId = workflowId,
            Status = "pending", InputJson = "{}", Attempts = 0, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.Jobs.Add(job);
        await db.SaveChangesAsync(token);
        await queue.EnqueueAsync(job.Id, token);
        return Results.Accepted($"/api/jobs/{job.Id}", ToResponse(job));
    }

    private static async Task<IResult> GetJobAsync(Guid jobId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var job = await db.Jobs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == jobId && x.TenantId == tenantId, token);
        return job is null ? Results.NotFound() : Results.Ok(ToResponse(job));
    }

    private static JobResponse ToResponse(PlatformJob x) =>
        new(x.Id, x.WorkflowDefinitionId, x.Status, x.Attempts, x.ResultJson, x.Error, x.CreatedAtUtc, x.CompletedAtUtc);

    private static bool TryContext(ClaimsPrincipal principal, out Guid tenantId, out string subject)
    {
        subject = principal.FindFirstValue("sub") ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue("tenant_id"), out tenantId) && !string.IsNullOrWhiteSpace(subject);
    }
}