using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.DataOps.Application;
using EngineeringProducts.Api.DataOps.Domain;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.DataOps.Api;

public sealed record CreateDataOpsPipelineVersionRequest(
    Guid ProjectId, string Slug, string Name, int Version, string DefinitionJson);

public sealed record DataOpsPipelineVersionResponse(
    Guid Id, Guid ProjectId, string Slug, string Name, int Version, string Provider,
    string PipelineType, string DefinitionSha256, string ValidationStatus, DateTimeOffset CreatedAtUtc);

public static class DataOpsEndpoints
{
    public static IEndpointRouteBuilder MapDataOpsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/dataops").RequireAuthorization("TenantAdmin");
        group.MapGet("/pipelines", ListAsync).WithName("ListDataOpsPipelineVersions");
        group.MapGet("/pipelines/{pipelineVersionId:guid}", GetAsync).WithName("GetDataOpsPipelineVersion");
        group.MapPost("/pipelines", CreateAsync).WithName("CreateDataOpsPipelineVersion")
            .WithMetadata(new RequestSizeLimitAttribute(72 * 1024));
        group.MapPost("/pipelines/validate", ValidateAsync).WithName("ValidateDataOpsPipelineDefinition")
            .WithMetadata(new RequestSizeLimitAttribute(72 * 1024));
        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        Guid projectId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!await db.Projects.AnyAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token))
            return Results.NotFound();
        var versions = await db.DataOpsPipelineVersions.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ProjectId == projectId)
            .OrderBy(x => x.Slug).ThenByDescending(x => x.Version)
            .Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(versions);
    }

    private static async Task<IResult> GetAsync(
        Guid pipelineVersionId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var version = await db.DataOpsPipelineVersions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == pipelineVersionId && x.TenantId == tenantId, token);
        if (version is null) return Results.NotFound();
        using var document = JsonDocument.Parse(version.DefinitionJson);
        return Results.Ok(new { pipeline = ToResponse(version), definition = document.RootElement.Clone() });
    }

    private static async Task<IResult> CreateAsync(
        CreateDataOpsPipelineVersionRequest request, ClaimsPrincipal principal,
        PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();
        var slug = request.Slug?.Trim().ToLowerInvariant();
        var name = request.Name?.Trim();
        if (request.ProjectId == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Length > 120 ||
            string.IsNullOrWhiteSpace(slug) || slug.Length is < 2 or > 64 ||
            !Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$") ||
            request.Version is < 1 or > 100000 || string.IsNullOrWhiteSpace(request.DefinitionJson))
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["pipeline"] = ["Project, name, valid slug, positive version and definition JSON are required."]
            });

        if (!await db.Projects.AnyAsync(x => x.Id == request.ProjectId && x.TenantId == tenantId && x.Status == "active", token))
            return Results.NotFound();

        var validation = DataOpsPipelineDefinitionValidator.Validate(request.DefinitionJson);
        if (!validation.IsValid)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["definition"] = validation.Errors.ToArray() });

        var secretReferences = DataOpsPipelineDefinitionValidator.GetSecretReferences(request.DefinitionJson);
        var availableSecretNames = await db.Secrets.AsNoTracking()
            .Where(x => x.TenantId == tenantId && secretReferences.Contains(x.Name))
            .Select(x => x.Name).ToListAsync(token);
        var missingSecrets = secretReferences.Except(availableSecretNames, StringComparer.Ordinal).ToArray();
        if (missingSecrets.Length > 0)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["secretRef"] = missingSecrets.Select(name => $"Secret reference '{name}' does not exist in this tenant's secret vault.").ToArray()
            });

        if (await db.DataOpsPipelineVersions.AnyAsync(x => x.TenantId == tenantId &&
            x.ProjectId == request.ProjectId && x.Slug == slug && x.Version == request.Version, token))
            return Results.Conflict(new { error = "That pipeline slug and version already exists in this project." });

        var entity = new DataOpsPipelineVersion
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ProjectId = request.ProjectId,
            Slug = slug, Name = name, Version = request.Version,
            Provider = validation.Provider, PipelineType = validation.PipelineType,
            DefinitionJson = request.DefinitionJson,
            DefinitionSha256 = DataOpsPipelineDefinitionValidator.Sha256(request.DefinitionJson),
            ValidationStatus = "validated", CreatedBySubjectId = subjectId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.DataOpsPipelineVersions.Add(entity);
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), TenantId = tenantId,
            ActorUserId = Guid.TryParse(subjectId, out var actorId) ? actorId : null,
            Action = "dataops.pipeline-version-created", Target = $"{slug}:{request.Version}",
            Outcome = "succeeded", CreatedAtUtc = entity.CreatedAtUtc
        });
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { error = "That pipeline slug and version already exists in this project." });
        }
        return Results.Created($"/api/dataops/pipelines/{entity.Id}", ToResponse(entity));
    }

    private static IResult ValidateAsync(JsonElement definition)
    {
        var result = DataOpsPipelineDefinitionValidator.Validate(definition.GetRawText());
        return result.IsValid ? Results.Ok(result) : Results.BadRequest(result);
    }

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) =>
        Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId);

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId, out string subjectId)
    {
        subjectId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId) &&
               !string.IsNullOrWhiteSpace(subjectId);
    }

    private static DataOpsPipelineVersionResponse ToResponse(DataOpsPipelineVersion x) =>
        new(x.Id, x.ProjectId, x.Slug, x.Name, x.Version, x.Provider, x.PipelineType,
            x.DefinitionSha256, x.ValidationStatus, x.CreatedAtUtc);
}
