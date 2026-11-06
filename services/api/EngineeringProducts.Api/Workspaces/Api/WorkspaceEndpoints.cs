using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Text.RegularExpressions;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.Workspaces.Api;

public sealed record CreateProjectRequest(string Name, string? Slug, string? Description);
public sealed record UpdateProjectRequest(string Name, string? Description);
public sealed record CreateEnvironmentRequest(string Name, string Tier);
public sealed record UpdateEnvironmentRequest(string Name, string Tier);
public sealed record ProjectResponse(Guid Id, string Slug, string Name, string Description, string Status, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);
public sealed record EnvironmentResponse(Guid Id, Guid ProjectId, string Slug, string Name, string Tier, string Status, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public static partial class WorkspaceEndpoints
{
    public static IEndpointRouteBuilder MapWorkspaceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/workspaces").RequireAuthorization(policy => policy.RequireRole("tenant-admin"));

        group.MapGet("/projects", ListProjectsAsync);
        group.MapGet("/projects/{projectId:guid}", GetProjectAsync);
        group.MapPost("/projects", CreateProjectAsync);
        group.MapPut("/projects/{projectId:guid}", UpdateProjectAsync);
        group.MapPost("/projects/{projectId:guid}/archive", ArchiveProjectAsync);
        group.MapGet("/projects/{projectId:guid}/environments", ListEnvironmentsAsync);
        group.MapPost("/projects/{projectId:guid}/environments", CreateEnvironmentAsync);
        group.MapPut("/projects/{projectId:guid}/environments/{environmentId:guid}", UpdateEnvironmentAsync);
        group.MapPost("/projects/{projectId:guid}/environments/{environmentId:guid}/archive", ArchiveEnvironmentAsync);
        return endpoints;
    }

    private static async Task<IResult> ListProjectsAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var projects = await db.Projects.AsNoTracking().Where(x => x.TenantId == tenantId && x.Status == "active")
            .OrderBy(x => x.Name).Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(projects);
    }

    private static async Task<IResult> GetProjectAsync(Guid projectId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var project = await db.Projects.AsNoTracking().SingleOrDefaultAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token);
        return project is null ? Results.NotFound() : Results.Ok(ToResponse(project));
    }

    private static async Task<IResult> CreateProjectAsync(CreateProjectRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var name = request.Name?.Trim();
        var description = request.Description?.Trim() ?? string.Empty;
        var slug = NormalizeSlug(request.Slug ?? name ?? string.Empty);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || description.Length > 1000 || slug.Length is < 2 or > 64 || !SlugPattern().IsMatch(slug))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["project"] = ["Provide a project name (1-120 characters), optional description (up to 1000 characters), and a valid 2-64 character slug using lowercase letters, numbers and hyphens."] });
        if (await db.Projects.AnyAsync(x => x.TenantId == tenantId && x.Slug == slug, token))
            return Results.Conflict(new { error = "A project with this slug already exists in the workspace." });

        var now = DateTimeOffset.UtcNow;
        var project = new PlatformProject { Id = Guid.NewGuid(), TenantId = tenantId, Name = name, Slug = slug, Description = description, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.Projects.Add(project);
        db.AuditEvents.Add(Audit(principal, tenantId, "project.created", project.Id.ToString(), now));
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Results.Conflict(new { error = "A project with this slug already exists in the workspace." }); }
        return Results.Created($"/api/workspaces/projects/{project.Id}", ToResponse(project));
    }

    private static async Task<IResult> UpdateProjectAsync(Guid projectId, UpdateProjectRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var project = await db.Projects.SingleOrDefaultAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token);
        if (project is null) return Results.NotFound();
        var name = request.Name?.Trim();
        var description = request.Description?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || description.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["project"] = ["Project name must be 1-120 characters and description at most 1000 characters."] });
        project.Name = name;
        project.Description = description;
        project.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit(principal, tenantId, "project.updated", project.Id.ToString(), project.UpdatedAtUtc));
        await db.SaveChangesAsync(token);
        return Results.Ok(ToResponse(project));
    }

    private static async Task<IResult> ArchiveProjectAsync(Guid projectId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var project = await db.Projects.SingleOrDefaultAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token);
        if (project is null) return Results.NotFound();
        project.Status = "archived";
        project.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit(principal, tenantId, "project.archived", project.Id.ToString(), project.UpdatedAtUtc));
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }

    private static async Task<IResult> ListEnvironmentsAsync(Guid projectId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!await db.Projects.AnyAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token)) return Results.NotFound();
        var environments = await db.Environments.AsNoTracking().Where(x => x.ProjectId == projectId && x.Status == "active")
            .OrderBy(x => x.Tier).ThenBy(x => x.Name).Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(environments);
    }

    private static async Task<IResult> CreateEnvironmentAsync(Guid projectId, CreateEnvironmentRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var project = await db.Projects.SingleOrDefaultAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token);
        if (project is null) return Results.NotFound();
        var name = request.Name?.Trim();
        var tier = request.Tier?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80 || tier is not ("development" or "test" or "staging" or "production"))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["environment"] = ["Provide a name (1-80 characters) and tier: development, test, staging or production."] });
        var slug = NormalizeSlug(name);
        if (slug.Length is < 2 or > 64 || !SlugPattern().IsMatch(slug))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Environment name must produce a valid slug with lowercase letters, numbers and hyphens."] });
        if (await db.Environments.AnyAsync(x => x.ProjectId == projectId && x.Slug == slug, token))
            return Results.Conflict(new { error = "An environment with this slug already exists in the project." });

        var now = DateTimeOffset.UtcNow;
        var environment = new PlatformEnvironment { Id = Guid.NewGuid(), ProjectId = projectId, Slug = slug, Name = name, Tier = tier, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.Environments.Add(environment);
        db.AuditEvents.Add(Audit(principal, tenantId, "environment.created", environment.Id.ToString(), now));
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Results.Conflict(new { error = "An environment with this slug already exists in the project." }); }
        project.UpdatedAtUtc = now;
        await db.SaveChangesAsync(token);
        return Results.Created($"/api/workspaces/projects/{projectId}/environments/{environment.Id}", ToResponse(environment));
    }

    private static async Task<IResult> ArchiveEnvironmentAsync(Guid projectId, Guid environmentId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var environment = await db.Environments.Where(x => x.ProjectId == projectId && x.Id == environmentId && x.Status == "active")
            .Join(db.Projects.Where(x => x.TenantId == tenantId && x.Status == "active"), e => e.ProjectId, p => p.Id, (e, _) => e)
            .SingleOrDefaultAsync(token);
        if (environment is null) return Results.NotFound();
        environment.Status = "archived";
        environment.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit(principal, tenantId, "environment.archived", environment.Id.ToString(), environment.UpdatedAtUtc));
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }

    private static async Task<IResult> UpdateEnvironmentAsync(Guid projectId, Guid environmentId, UpdateEnvironmentRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var environment = await db.Environments.Where(x => x.ProjectId == projectId && x.Id == environmentId && x.Status == "active")
            .Join(db.Projects.Where(x => x.TenantId == tenantId && x.Status == "active"), e => e.ProjectId, p => p.Id, (e, _) => e)
            .SingleOrDefaultAsync(token);
        if (environment is null) return Results.NotFound();
        var name = request.Name?.Trim();
        var tier = request.Tier?.Trim().ToLowerInvariant();
        var slug = NormalizeSlug(name ?? string.Empty);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80 || tier is not ("development" or "test" or "staging" or "production") || slug.Length is < 2 or > 64 || !SlugPattern().IsMatch(slug))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["environment"] = ["Provide a valid name and tier: development, test, staging or production."] });
        environment.Name = name;
        environment.Slug = slug;
        environment.Tier = tier;
        environment.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit(principal, tenantId, "environment.updated", environment.Id.ToString(), environment.UpdatedAtUtc));
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Results.Conflict(new { error = "An environment with this slug already exists in the project." }); }
        return Results.Ok(ToResponse(environment));
    }

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) => Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId);
    private static ProjectResponse ToResponse(PlatformProject x) => new(x.Id, x.Slug, x.Name, x.Description, x.Status, x.CreatedAtUtc, x.UpdatedAtUtc);
    private static EnvironmentResponse ToResponse(PlatformEnvironment x) => new(x.Id, x.ProjectId, x.Slug, x.Name, x.Tier, x.Status, x.CreatedAtUtc, x.UpdatedAtUtc);
    private static PlatformAuditEvent Audit(ClaimsPrincipal principal, Guid tenantId, string action, string target, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var actor) ? actor : null,
        Action = action, Target = target, Outcome = "succeeded", CreatedAtUtc = now
    };
    private static string NormalizeSlug(string value) => string.Join("-", SlugPart().Matches(value.ToLowerInvariant()).Select(x => x.Value)).Trim('-');
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)] private static partial Regex SlugPattern();
    [GeneratedRegex("[a-z0-9]+", RegexOptions.CultureInvariant)] private static partial Regex SlugPart();
}
