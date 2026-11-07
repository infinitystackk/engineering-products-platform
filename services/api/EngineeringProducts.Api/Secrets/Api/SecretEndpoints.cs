using System.Security.Claims;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Secrets.Application;
using EngineeringProducts.Api.Secrets.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Secrets.Api;

public sealed record CreateSecretRequest(string Name, string Value);
public sealed record SecretMetadataResponse(Guid Id, string Name, int KeyVersion, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public static class SecretEndpoints
{
    public static IEndpointRouteBuilder MapSecretEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/secrets")
            .RequireAuthorization(policy => policy.RequireRole("tenant-admin"));

        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapDelete("/{secretId:guid}", DeleteAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var items = await db.Secrets.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Name)
            .Select(x => new SecretMetadataResponse(x.Id, x.Name, x.KeyVersion, x.CreatedAtUtc, x.UpdatedAtUtc))
            .ToListAsync(token);
        return Results.Ok(items);
    }

    private static async Task<IResult> CreateAsync(
        CreateSecretRequest request, ClaimsPrincipal principal, PlatformDbContext db, SecretVault vault, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!vault.IsConfigured)
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Secret encryption is not configured.");
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || string.IsNullOrEmpty(request.Value) || request.Value.Length > 16384)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["secret"] = ["Provide a name (1-120 characters) and a value (1-16384 characters)."] });
        if (await db.Secrets.AnyAsync(x => x.TenantId == tenantId && x.Name == name, token))
            return Results.Conflict(new { error = "A secret with this name already exists in the tenant." });

        var id = Guid.NewGuid();
        var envelope = vault.Protect(tenantId, id, request.Value);
        var now = DateTimeOffset.UtcNow;
        var secret = new PlatformSecret
        {
            Id = id, TenantId = tenantId, Name = name,
            Ciphertext = envelope.Ciphertext, Nonce = envelope.Nonce,
            AuthenticationTag = envelope.AuthenticationTag, KeyVersion = envelope.KeyVersion,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.Secrets.Add(secret);
        await db.SaveChangesAsync(token);
        return Results.Created($"/api/secrets/{id}", new SecretMetadataResponse(id, name, envelope.KeyVersion, now, now));
    }

    private static async Task<IResult> DeleteAsync(Guid secretId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var secret = await db.Secrets.SingleOrDefaultAsync(x => x.Id == secretId && x.TenantId == tenantId, token);
        if (secret is null) return Results.NotFound();
        if (await db.Integrations.AnyAsync(x => x.CredentialSecretId == secretId && x.TenantId == tenantId, token))
            return Results.Conflict(new { error = "The secret is referenced by an integration. Remove or rotate that integration first." });
        db.Secrets.Remove(secret);
        await db.SaveChangesAsync(token);
        return Results.NoContent();
    }

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) =>
        Guid.TryParse(principal.FindFirstValue("tenant_id"), out tenantId);
}