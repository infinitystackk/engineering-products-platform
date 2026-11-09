using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.RegularExpressions;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.DataOps.Domain;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.DataOps.Api;

public sealed record CreateDataOpsDeploymentTargetRequest(
    Guid ProjectId, Guid EnvironmentId, string Name, string Provider, string CiProvider,
    string OidcIssuer, string OidcSubject, string OidcAudience);

public sealed record DataOpsDeploymentTargetResponse(
    Guid Id, Guid ProjectId, Guid EnvironmentId, string Name, string Provider, string CiProvider,
    string OidcIssuer, string OidcSubject, string OidcAudience, string StateBackend,
    string StateKey, bool RequireApproval, string Status, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public static partial class DataOpsDeploymentEndpoints
{
    private static readonly Regex GitHubSubject = new(
        @"^repo:[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+:(environment:[A-Za-z0-9_.-]+|ref:refs/heads/[A-Za-z0-9_./-]+)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex AzureDevOpsLegacyIssuer = new(
        @"^https://vstoken\.dev\.azure\.com/[0-9a-fA-F-]{36}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex MicrosoftEntraIssuer = new(
        @"^https://login\.microsoftonline\.com/[0-9a-fA-F-]{36}/v2\.0$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex AzureDevOpsLegacySubject = new(
        @"^sc://[A-Za-z0-9_.-]+/[A-Za-z0-9_. -]+/[A-Za-z0-9_. -]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex MicrosoftEntraSubject = new(
        @"^(sc://[A-Za-z0-9_.-]+/[A-Za-z0-9_. -]+/[A-Za-z0-9_. -]+|/eid1/[A-Za-z0-9_./:-]{8,450}|[A-Za-z0-9._:/-]{8,350}/sc/[A-Za-z0-9._-]{1,128})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static IEndpointRouteBuilder MapDataOpsDeploymentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/dataops/deployment-targets").RequireAuthorization("TenantAdmin");
        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        Guid projectId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!await db.Projects.AnyAsync(x => x.Id == projectId && x.TenantId == tenantId && x.Status == "active", token))
            return Results.NotFound();
        var items = await db.DataOpsDeploymentTargets.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ProjectId == projectId && x.Status == "active")
            .OrderBy(x => x.Name).Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(items);
    }

    private static async Task<IResult> CreateAsync(
        CreateDataOpsDeploymentTargetRequest request, ClaimsPrincipal principal,
        PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId, out var subjectId)) return Results.Unauthorized();
        var name = request.Name?.Trim();
        var provider = request.Provider?.Trim().ToLowerInvariant();
        var ci = request.CiProvider?.Trim().ToLowerInvariant();
        var issuer = request.OidcIssuer?.Trim().TrimEnd('/');
        var oidcSubject = request.OidcSubject?.Trim();
        var audience = request.OidcAudience?.Trim();
        if (request.ProjectId == Guid.Empty || request.EnvironmentId == Guid.Empty ||
            string.IsNullOrWhiteSpace(name) || name.Length > 120 ||
            provider is not ("azure" or "aws" or "gcp") ||
            ci is not ("github-actions" or "azure-devops") ||
            string.IsNullOrWhiteSpace(issuer) || issuer.Length > 500 ||
            string.IsNullOrWhiteSpace(oidcSubject) || oidcSubject.Length > 500 ||
            oidcSubject.Contains('*') ||
            string.IsNullOrWhiteSpace(audience) || audience.Length > 500)
            return Results.ValidationProblem(new Dictionary<string, string[]> {
                ["target"] = ["Provide a name, supported cloud and CI provider, exact OIDC issuer/subject and audience. Wildcard subjects are not allowed."]
            });

        var oidcValid = ci == "github-actions"
            ? issuer == "https://token.actions.githubusercontent.com" && GitHubSubject.IsMatch(oidcSubject) &&
              (provider == "aws" ? audience == "sts.amazonaws.com" :
               provider == "azure" ? audience == "api://AzureADTokenExchange" :
               audience.StartsWith("//iam.googleapis.com/", StringComparison.Ordinal))
            : MicrosoftEntraIssuer.IsMatch(issuer)
                ? (provider == "azure" && MicrosoftEntraSubject.IsMatch(oidcSubject) && audience == "api://AzureADTokenExchange") ||
                  (provider == "gcp" && MicrosoftEntraSubject.IsMatch(oidcSubject) && audience == "fb60f99c-7a34-4190-8149-302f77469936")
                : AzureDevOpsLegacyIssuer.IsMatch(issuer) && AzureDevOpsLegacySubject.IsMatch(oidcSubject) &&
                  (provider == "aws" ? audience == "api://AzureADTokenExchange" :
                   provider == "azure" ? audience == "api://AzureADTokenExchange" :
                   provider == "gcp" && (audience == "api://AzureADTokenExchange" ||
                       audience == "fb60f99c-7a34-4190-8149-302f77469936" ||
                       audience.StartsWith("//iam.googleapis.com/", StringComparison.Ordinal)));
        if (!oidcValid)
            return Results.ValidationProblem(new Dictionary<string, string[]> {
                ["oidc"] = ["OIDC issuer, exact subject and audience do not match the selected CI/cloud provider. For Azure DevOps, Microsoft Entra issuer tokens use the Azure Token Exchange audience for Azure and the fixed Azure DevOps audience for Google Cloud; AWS uses the legacy issuer and Azure Token Exchange audience. Configure a non-wildcard workload identity subject."]
            });

        var project = await db.Projects.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == request.ProjectId && x.TenantId == tenantId && x.Status == "active", token);
        if (project is null) return Results.NotFound();
        var environment = await db.Environments.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == request.EnvironmentId && x.ProjectId == project.Id && x.Status == "active", token);
        if (environment is null) return Results.ValidationProblem(new Dictionary<string, string[]> {
            ["environmentId"] = ["The environment must be active and belong to the selected project."]
        });

        if (await db.DataOpsDeploymentTargets.AnyAsync(x => x.TenantId == tenantId &&
            x.ProjectId == project.Id && x.EnvironmentId == environment.Id && x.Name == name && x.Status == "active", token))
            return Results.Conflict(new { error = "An active deployment target with this name already exists for the environment." });

        var now = DateTimeOffset.UtcNow;
        var backend = provider switch { "aws" => "s3", "azure" => "azure-blob", _ => "gcs" };
        var stateKey = $"dataops/{tenantId:N}/{project.Id:N}/{provider}/{environment.Slug}/terraform.tfstate";
        var target = new DataOpsDeploymentTarget {
            Id = Guid.NewGuid(), TenantId = tenantId, ProjectId = project.Id, EnvironmentId = environment.Id,
            Name = name, Provider = provider!, CiProvider = ci!, OidcIssuer = issuer!,
            OidcSubject = oidcSubject!, OidcAudience = audience!, StateBackend = backend,
            StateKey = stateKey, RequireApproval = environment.Tier.Equals("production", StringComparison.OrdinalIgnoreCase),
            Status = "active", CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.DataOpsDeploymentTargets.Add(target);
        db.AuditEvents.Add(new PlatformAuditEvent {
            Id = Guid.NewGuid(), TenantId = tenantId,
            ActorUserId = Guid.TryParse(subjectId, out var actorId) ? actorId : null,
            Action = "dataops.deployment-target-created", Target = $"{provider}/{environment.Slug}/{name}",
            Outcome = "succeeded", CreatedAtUtc = now
        });
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Results.Conflict(new { error = "An active deployment target with this name already exists for the environment." }); }
        return Results.Created($"/api/dataops/deployment-targets/{target.Id}", ToResponse(target));
    }

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) =>
        Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId);

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId, out string subjectId)
    {
        subjectId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId) &&
               !string.IsNullOrWhiteSpace(subjectId);
    }

    private static DataOpsDeploymentTargetResponse ToResponse(DataOpsDeploymentTarget x) =>
        new(x.Id, x.ProjectId, x.EnvironmentId, x.Name, x.Provider, x.CiProvider, x.OidcIssuer,
            x.OidcSubject, x.OidcAudience, x.StateBackend, x.StateKey, x.RequireApproval,
            x.Status, x.CreatedAtUtc, x.UpdatedAtUtc);
}
