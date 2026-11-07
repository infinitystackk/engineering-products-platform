using System.Security.Claims;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Integrations.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Integrations.Api;

public sealed record CreateIntegrationRequest(string Name, string Provider, Guid CredentialSecretId, JsonElement? Configuration);
public sealed record IntegrationResponse(Guid Id, string Name, string Provider, Guid CredentialSecretId, string Status, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public static class IntegrationEndpoints
{
    private static readonly HashSet<string> Providers = new(StringComparer.OrdinalIgnoreCase)
    {
        "github", "azure-devops", "azure", "aws", "gcp", "container-registry",
        "kubernetes", "helm", "argocd", "prometheus"
    };

    public static IEndpointRouteBuilder MapIntegrationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/integrations")
            .RequireAuthorization(policy => policy.RequireRole("tenant-admin"));
        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapDelete("/{integrationId:guid}", DeleteAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var rows = await db.Integrations.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Provider).ThenBy(x => x.Name)
            .Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(rows);
    }

    private static async Task<IResult> CreateAsync(CreateIntegrationRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var name = request.Name?.Trim();
        var provider = request.Provider?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || provider is null || !Providers.Contains(provider))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["integration"] = ["Provide a name (1-120 characters) and a supported provider."] });
        if (!await db.Secrets.AnyAsync(x => x.Id == request.CredentialSecretId && x.TenantId == tenantId, token))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["credentialSecretId"] = ["The credential secret must belong to the authenticated tenant."] });

        JsonElement config;
        if (request.Configuration is { } supplied)
        {
            if (supplied.ValueKind != JsonValueKind.Object || supplied.GetRawText().Length > 16384)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["configuration"] = ["Configuration must be a JSON object no larger than 16 KiB."] });
            config = supplied;
        }
        else
        {
            using var emptyConfiguration = JsonDocument.Parse("{}");
            config = emptyConfiguration.RootElement.Clone();
        }
        if (ContainsSecretLikeProperty(config))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["configuration"] = ["Credentials must be stored in the secret vault, not integration configuration."] });
        if (await db.Integrations.AnyAsync(x => x.TenantId == tenantId && x.Provider == provider && x.Name == name, token))
            return Results.Conflict(new { error = "An integration with this provider and name already exists in the tenant." });
        var now = DateTimeOffset.UtcNow;
        var integration = new PlatformIntegration
        {
            Id = Guid.NewGuid(), TenantId = tenantId, CredentialSecretId = request.CredentialSecretId,
            Name = name, Provider = provider, ConfigurationJson = config.GetRawText(),
            Status = "configured", CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.Integrations.Add(integration);
        await db.SaveChangesAsync(token);
        return Results.Created($"/api/integrations/{integration.Id}", ToResponse(integration));
    }

    private static async Task<IResult> DeleteAsync(Guid integrationId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var integration = await db.Integrations.SingleOrDefaultAsync(x => x.Id == integrationId && x.TenantId == tenantId, token);
        if (integration is null) return Results.NotFound();
        db.Integrations.Remove(integration);
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }

    private static bool ContainsSecretLikeProperty(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                var key = property.Name;
                if (key.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
                    key.Contains("token", StringComparison.OrdinalIgnoreCase) ||
                    key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
                    key.Contains("credential", StringComparison.OrdinalIgnoreCase) ||
                    key.Contains("privatekey", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("key", StringComparison.OrdinalIgnoreCase) ||
                    key.EndsWith("key", StringComparison.OrdinalIgnoreCase) ||
                    key.Contains("authorization", StringComparison.OrdinalIgnoreCase))
                    return true;
                if (ContainsSecretLikeProperty(property.Value)) return true;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray().Any(ContainsSecretLikeProperty);
        }
        else if (element.ValueKind == JsonValueKind.String)
        {
            var value = element.GetString() ?? string.Empty;
            if (value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                return true;
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.UserInfo))
                return true;
        }
        return false;
    }

    private static IntegrationResponse ToResponse(PlatformIntegration x) =>
        new(x.Id, x.Name, x.Provider, x.CredentialSecretId, x.Status, x.CreatedAtUtc, x.UpdatedAtUtc);

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) =>
        Guid.TryParse(principal.FindFirstValue("tenant_id"), out tenantId);
}