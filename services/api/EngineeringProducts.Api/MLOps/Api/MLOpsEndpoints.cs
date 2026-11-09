using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.MLOps.Application;
using EngineeringProducts.Api.MLOps.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.MLOps.Api;

public sealed record CreateMLOpsModelVersionRequest(Guid ProjectId, Guid ArtifactId, string Slug, string Name, int Version, string Framework, string Task, string ModelFormat, string MetadataJson);
public sealed record CreateMLOpsEvaluationRequest(Guid ReportArtifactId, string DatasetFingerprint, string Evaluator, string MetricsJson);
public sealed record CreateMLOpsPromotionRequest(Guid EnvironmentId, string Stage);
public sealed record MLOpsModelVersionResponse(Guid Id, Guid ProjectId, Guid ArtifactId, string Slug, string Name, int Version, string Framework, string Task, string ModelFormat, string ArtifactSha256, string MetadataJson, DateTimeOffset CreatedAtUtc);
public sealed record MLOpsEvaluationResponse(Guid Id, Guid ModelVersionId, Guid ReportArtifactId, string DatasetFingerprint, string Evaluator, string MetricsJson, string Status, DateTimeOffset CreatedAtUtc);
public sealed record MLOpsPromotionResponse(Guid Id, Guid ModelVersionId, Guid EnvironmentId, string Stage, string Status, DateTimeOffset CreatedAtUtc);

public static partial class MLOpsEndpoints
{
    public static IEndpointRouteBuilder MapMLOpsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/mlops").RequireAuthorization("TenantAdmin");
        group.MapGet("/models", ListModelsAsync);
        group.MapGet("/models/{modelVersionId:guid}", GetModelAsync);
        group.MapPost("/models", CreateModelAsync);
        group.MapGet("/models/{modelVersionId:guid}/evaluations", ListEvaluationsAsync);
        group.MapPost("/models/{modelVersionId:guid}/evaluations", CreateEvaluationAsync);
        group.MapGet("/models/{modelVersionId:guid}/promotions", ListPromotionsAsync);
        group.MapPost("/models/{modelVersionId:guid}/promotions", CreatePromotionAsync);
        return endpoints;
    }

    private static async Task<IResult> ListModelsAsync(Guid projectId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!await db.Projects.AnyAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token)) return Results.NotFound();
        var models = await db.MLOpsModelVersions.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProjectId == projectId)
            .OrderBy(x => x.Slug).ThenByDescending(x => x.Version).Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(models);
    }

    private static async Task<IResult> GetModelAsync(Guid modelVersionId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var model = await db.MLOpsModelVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == modelVersionId && x.TenantId == tenantId, token);
        if (model is null) return Results.NotFound();
        var evaluations = await db.MLOpsEvaluations.AsNoTracking().Where(x => x.ModelVersionId == model.Id && x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAtUtc).Select(x => ToResponse(x)).ToListAsync(token);
        var promotions = await db.MLOpsPromotions.AsNoTracking().Where(x => x.ModelVersionId == model.Id && x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAtUtc).Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(new { model = ToResponse(model), evaluations, promotions });
    }

    private static async Task<IResult> CreateModelAsync(CreateMLOpsModelVersionRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();
        var slug = request.Slug?.Trim().ToLowerInvariant();
        var name = request.Name?.Trim();
        if (request.ProjectId == Guid.Empty || request.ArtifactId == Guid.Empty || string.IsNullOrWhiteSpace(name) || name.Length > 120 ||
            string.IsNullOrWhiteSpace(slug) || slug.Length is < 2 or > 64 || !SlugPattern().IsMatch(slug) || request.Version is < 1 or > 100000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["model"] = ["Project, artifact, valid model slug/name and positive version are required."] });
        if (!await db.Projects.AnyAsync(x => x.Id == request.ProjectId && x.TenantId == tenantId && x.Status == "active", token)) return Results.NotFound();
        var artifact = await db.Artifacts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.ArtifactId && x.TenantId == tenantId, token);
        if (artifact is null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["artifactId"] = ["The model artifact must exist in this tenant's artifact registry."] });
        var validation = MLOpsModelValidator.Validate(request.Framework, request.Task, request.ModelFormat, request.MetadataJson);
        if (!validation.IsValid) return Results.ValidationProblem(new Dictionary<string, string[]> { ["model"] = validation.Errors });
        if (await db.MLOpsModelVersions.AnyAsync(x => x.TenantId == tenantId && x.ProjectId == request.ProjectId && x.Slug == slug && x.Version == request.Version, token))
            return Results.Conflict(new { error = "That model slug and version already exists in this project." });
        var now = DateTimeOffset.UtcNow;
        var entity = new MLOpsModelVersion
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ProjectId = request.ProjectId, ArtifactId = artifact.Id,
            Slug = slug, Name = name, Version = request.Version, Framework = validation.Framework, Task = validation.Task,
            ModelFormat = validation.Format, ArtifactSha256 = artifact.Sha256, MetadataJson = request.MetadataJson,
            CreatedBySubjectId = subjectId, CreatedAtUtc = now
        };
        db.MLOpsModelVersions.Add(entity);
        db.AuditEvents.Add(Audit(tenantId, subjectId, "mlops.model-version-registered", $"{slug}:{request.Version}", now));
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Results.Conflict(new { error = "That model slug and version already exists in this project." }); }
        return Results.Created($"/api/mlops/models/{entity.Id}", ToResponse(entity));
    }

    private static async Task<IResult> ListEvaluationsAsync(Guid modelVersionId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!await db.MLOpsModelVersions.AnyAsync(x => x.Id == modelVersionId && x.TenantId == tenantId, token)) return Results.NotFound();
        var items = await db.MLOpsEvaluations.AsNoTracking().Where(x => x.ModelVersionId == modelVersionId && x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAtUtc).Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(items);
    }

    private static async Task<IResult> CreateEvaluationAsync(Guid modelVersionId, CreateMLOpsEvaluationRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();
        var model = await db.MLOpsModelVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == modelVersionId && x.TenantId == tenantId, token);
        if (model is null) return Results.NotFound();
        var evaluator = request.Evaluator?.Trim();
        string? metricsError = null;
        if (request.ReportArtifactId == Guid.Empty || !MLOpsModelValidator.IsSha256(request.DatasetFingerprint) ||
            string.IsNullOrWhiteSpace(evaluator) || evaluator.Length > 120 || !TryValidateMetrics(request.MetricsJson, out metricsError))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["evaluation"] = [metricsError ?? "Report artifact, dataset SHA-256, evaluator and valid numeric metrics are required."] });
        var report = await db.Artifacts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.ReportArtifactId && x.TenantId == tenantId, token);
        if (report is null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["reportArtifactId"] = ["The evaluation report must exist in this tenant's artifact registry."] });
        var now = DateTimeOffset.UtcNow;
        var evaluation = new MLOpsEvaluation
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ProjectId = model.ProjectId, ModelVersionId = model.Id,
            ReportArtifactId = report.Id, DatasetFingerprint = request.DatasetFingerprint.ToLowerInvariant(),
            Evaluator = evaluator!, MetricsJson = request.MetricsJson, Status = "recorded",
            CreatedBySubjectId = subjectId, CreatedAtUtc = now
        };
        db.MLOpsEvaluations.Add(evaluation);
        db.AuditEvents.Add(Audit(tenantId, subjectId, "mlops.model-evaluation-recorded", model.Slug + ":" + model.Version, now));
        await db.SaveChangesAsync(token);
        return Results.Created($"/api/mlops/models/{model.Id}/evaluations", ToResponse(evaluation));
    }

    private static async Task<IResult> ListPromotionsAsync(Guid modelVersionId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!await db.MLOpsModelVersions.AnyAsync(x => x.Id == modelVersionId && x.TenantId == tenantId, token)) return Results.NotFound();
        var items = await db.MLOpsPromotions.AsNoTracking().Where(x => x.ModelVersionId == modelVersionId && x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAtUtc).Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(items);
    }

    private static async Task<IResult> CreatePromotionAsync(Guid modelVersionId, CreateMLOpsPromotionRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();
        var model = await db.MLOpsModelVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == modelVersionId && x.TenantId == tenantId, token);
        if (model is null) return Results.NotFound();
        var stage = request.Stage?.Trim().ToLowerInvariant();
        if (stage is not ("development" or "test" or "staging" or "production"))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["stage"] = ["Stage must be development, test, staging or production."] });
        if (stage == "production")
            return Results.Conflict(new { error = "Production model promotion is blocked until the shared approval and deployment workflow is integrated." });
        var environment = await db.Environments.AsNoTracking()
            .Join(db.Projects.Where(x => x.TenantId == tenantId && x.Status == "active"), e => e.ProjectId, p => p.Id, (e, p) => e)
            .SingleOrDefaultAsync(x => x.Id == request.EnvironmentId && x.ProjectId == model.ProjectId && x.Status == "active", token);
        if (environment is null) return Results.NotFound();
        if (!string.Equals(environment.Tier, stage, StringComparison.OrdinalIgnoreCase))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["environmentId"] = ["The selected environment tier must match the requested promotion stage."] });
        if (stage == "staging" && !await db.MLOpsEvaluations.AnyAsync(x => x.ModelVersionId == model.Id && x.TenantId == tenantId, token))
            return Results.Conflict(new { error = "A recorded evaluation report is required before staging promotion." });
        var now = DateTimeOffset.UtcNow;
        var promotion = new MLOpsPromotion
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ProjectId = model.ProjectId, ModelVersionId = model.Id,
            EnvironmentId = environment.Id, Stage = stage, Status = "promoted", CreatedBySubjectId = subjectId, CreatedAtUtc = now
        };
        db.MLOpsPromotions.Add(promotion);
        db.AuditEvents.Add(Audit(tenantId, subjectId, "mlops.model-promoted", $"{model.Slug}:{model.Version}/{stage}", now));
        await db.SaveChangesAsync(token);
        return Results.Created($"/api/mlops/models/{model.Id}/promotions", ToResponse(promotion));
    }

    private static bool TryValidateMetrics(string? json, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(json) || json.Length > 16 * 1024) { error = "metricsJson is required and must not exceed 16 KiB."; return false; }
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 3 });
            var values = document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement.EnumerateObject().ToArray() : [];
            if (values.Length == 0) { error = "metricsJson must be a non-empty JSON object."; return false; }
            if (values.Length > 32 || values.Any(x => x.Value.ValueKind != JsonValueKind.Number || !x.Value.TryGetDouble(out var value) || !double.IsFinite(value)))
            { error = "metricsJson must contain at most 32 finite numeric values."; return false; }
            return true;
        }
        catch (JsonException) { error = "metricsJson must contain valid JSON."; return false; }
    }

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) =>
        Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId);
    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId, out string subjectId)
    {
        subjectId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId) && !string.IsNullOrWhiteSpace(subjectId);
    }
    private static PlatformAuditEvent Audit(Guid tenantId, string subjectId, string action, string target, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = Guid.TryParse(subjectId, out var actorId) ? actorId : null,
        Action = action, Target = target, Outcome = "succeeded", CreatedAtUtc = now
    };
    private static MLOpsModelVersionResponse ToResponse(MLOpsModelVersion x) =>
        new(x.Id, x.ProjectId, x.ArtifactId, x.Slug, x.Name, x.Version, x.Framework, x.Task, x.ModelFormat, x.ArtifactSha256, x.MetadataJson, x.CreatedAtUtc);
    private static MLOpsEvaluationResponse ToResponse(MLOpsEvaluation x) =>
        new(x.Id, x.ModelVersionId, x.ReportArtifactId, x.DatasetFingerprint, x.Evaluator, x.MetricsJson, x.Status, x.CreatedAtUtc);
    private static MLOpsPromotionResponse ToResponse(MLOpsPromotion x) =>
        new(x.Id, x.ModelVersionId, x.EnvironmentId, x.Stage, x.Status, x.CreatedAtUtc);
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
