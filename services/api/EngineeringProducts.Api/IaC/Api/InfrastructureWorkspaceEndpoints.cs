using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.IaC.Domain;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.IaC.Api;

public sealed record InfrastructureWorkspaceRequest(
    string Name,
    string Provider,
    string Environment,
    string ProjectName,
    string Region,
    string NetworkCidr,
    string SubnetCidr,
    bool ApprovalRequired,
    Guid? ProjectId);

public sealed record InfrastructureWorkspaceResponse(
    Guid Id,
    Guid? ProjectId,
    string Name,
    string Provider,
    string Environment,
    string Region,
    string PackageSha256,
    string Status,
    JsonElement Configuration,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public static class InfrastructureWorkspaceEndpoints
{
    public static IEndpointRouteBuilder MapInfrastructureWorkspaceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/iac/workspaces")
            .RequireAuthorization("TenantAdmin");

        group.MapGet("", ListAsync).WithName("ListInfrastructureWorkspaces");
        group.MapGet("/{workspaceId:guid}", GetAsync).WithName("GetInfrastructureWorkspace");
        group.MapPost("", CreateAsync).WithName("CreateInfrastructureWorkspace");
        group.MapPut("/{workspaceId:guid}", UpdateAsync).WithName("UpdateInfrastructureWorkspace");
        group.MapPost("/{workspaceId:guid}/archive", ArchiveAsync).WithName("ArchiveInfrastructureWorkspace");
        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var workspaces = await db.InfrastructureWorkspaces.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Status == "active")
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id, x.ProjectId, x.Name, x.Provider, x.Environment, x.Region,
                x.PackageSha256, x.Status, x.ConfigurationJson, x.CreatedAtUtc, x.UpdatedAtUtc
            })
            .ToListAsync(token);
        return Results.Ok(workspaces.Select(ToResponse));
    }

    private static async Task<IResult> GetAsync(
        Guid workspaceId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var workspace = await db.InfrastructureWorkspaces.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == workspaceId && x.TenantId == tenantId && x.Status == "active", token);
        return workspace is null ? Results.NotFound() : Results.Ok(ToResponse(workspace));
    }

    private static Task<IResult> CreateAsync(
        InfrastructureWorkspaceRequest request, ClaimsPrincipal principal,
        PlatformDbContext db, CancellationToken token) =>
        SaveAsync(null, request, principal, db, token);

    private static Task<IResult> UpdateAsync(
        Guid workspaceId, InfrastructureWorkspaceRequest request, ClaimsPrincipal principal,
        PlatformDbContext db, CancellationToken token) =>
        SaveAsync(workspaceId, request, principal, db, token);

    private static async Task<IResult> SaveAsync(
        Guid? workspaceId, InfrastructureWorkspaceRequest request, ClaimsPrincipal principal,
        PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();

        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["name"] = ["Workspace name is required and must be at most 120 characters."]
            });

        if (request.ProjectId is Guid projectId &&
            !await db.Projects.AnyAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token))
            return Results.NotFound();

        var configurationJson = JsonSerializer.Serialize(new
        {
            schemaVersion = "1.0",
            provider = request.Provider,
            environment = request.Environment,
            projectName = request.ProjectName,
            region = request.Region,
            networkCidr = request.NetworkCidr,
            subnetCidr = request.SubnetCidr,
            approvalRequired = request.ApprovalRequired || request.Environment == "production"
        });
        var generated = InfrastructureConfigurationGenerator.Generate(configurationJson);
        if (!generated.IsValid || generated.Package is null)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["configuration"] = generated.Errors.ToArray()
            });

        var existing = workspaceId is Guid id
            ? await db.InfrastructureWorkspaces.SingleOrDefaultAsync(
                x => x.Id == id && x.TenantId == tenantId && x.Status == "active", token)
            : null;
        if (workspaceId is not null && existing is null) return Results.NotFound();

        var duplicateName = await db.InfrastructureWorkspaces.AnyAsync(
            x => x.TenantId == tenantId && x.Name == name && x.Status == "active" &&
                 (workspaceId == null || x.Id != workspaceId.Value), token);
        if (duplicateName)
            return Results.Conflict(new { error = "An active infrastructure workspace with this name already exists." });

        var now = DateTimeOffset.UtcNow;
        var workspace = existing ?? new InfrastructureWorkspace
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = name,
            Provider = request.Provider,
            Environment = request.Environment,
            Region = request.Region,
            ConfigurationJson = configurationJson,
            PackageSha256 = generated.Package.PackageSha256,
            CreatedBySubjectId = subjectId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        workspace.ProjectId = request.ProjectId;
        workspace.Name = name;
        workspace.Provider = request.Provider;
        workspace.Environment = request.Environment;
        workspace.Region = request.Region;
        workspace.ConfigurationJson = configurationJson;
        workspace.PackageSha256 = generated.Package.PackageSha256;
        workspace.UpdatedAtUtc = now;

        if (existing is null) db.InfrastructureWorkspaces.Add(workspace);
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ActorUserId = Guid.TryParse(subjectId, out var actorId) ? actorId : null,
            Action = existing is null ? "iac.workspace-created" : "iac.workspace-updated",
            Target = workspace.Id.ToString(),
            Outcome = "succeeded",
            CreatedAtUtc = now
        });

        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { error = "An active infrastructure workspace with this name already exists." });
        }

        return existing is null
            ? Results.Created($"/api/iac/workspaces/{workspace.Id}", ToResponse(workspace))
            : Results.Ok(ToResponse(workspace));
    }

    private static async Task<IResult> ArchiveAsync(
        Guid workspaceId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();
        var workspace = await db.InfrastructureWorkspaces.SingleOrDefaultAsync(
            x => x.Id == workspaceId && x.TenantId == tenantId && x.Status == "active", token);
        if (workspace is null) return Results.NotFound();

        workspace.Status = "archived";
        workspace.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ActorUserId = Guid.TryParse(subjectId, out var actorId) ? actorId : null,
            Action = "iac.workspace-archived",
            Target = workspace.Id.ToString(),
            Outcome = "succeeded",
            CreatedAtUtc = workspace.UpdatedAtUtc
        });
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }

    private static bool TryContext(ClaimsPrincipal principal, out Guid tenantId, out string subjectId)
    {
        subjectId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId) &&
               !string.IsNullOrWhiteSpace(subjectId);
    }

    private static InfrastructureWorkspaceResponse ToResponse(InfrastructureWorkspace workspace) =>
        ToResponse(new WorkspaceProjection(workspace.Id, workspace.ProjectId, workspace.Name, workspace.Provider,
            workspace.Environment, workspace.Region, workspace.PackageSha256, workspace.Status,
            workspace.ConfigurationJson, workspace.CreatedAtUtc, workspace.UpdatedAtUtc));

    private static InfrastructureWorkspaceResponse ToResponse(WorkspaceProjection workspace)
    {
        using var document = JsonDocument.Parse(workspace.ConfigurationJson);
        return new InfrastructureWorkspaceResponse(workspace.Id, workspace.ProjectId, workspace.Name,
            workspace.Provider, workspace.Environment, workspace.Region, workspace.PackageSha256,
            workspace.Status, document.RootElement.Clone(), workspace.CreatedAtUtc, workspace.UpdatedAtUtc);
    }

    private sealed record WorkspaceProjection(
        Guid Id, Guid? ProjectId, string Name, string Provider, string Environment, string Region,
        string PackageSha256, string Status, string ConfigurationJson,
        DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);
}
