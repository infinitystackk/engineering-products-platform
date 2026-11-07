using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Kubernetes.Application;
using EngineeringProducts.Api.Kubernetes.Domain;
using EngineeringProducts.Api.Secrets.Application;
using EngineeringProducts.Api.Secrets.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Kubernetes.Api;

public sealed record CreateKubernetesClusterRequest(string Name, string Endpoint, string BearerToken, Guid? ProjectId = null);
public sealed record RotateKubernetesCredentialRequest(string BearerToken);
public sealed record KubernetesClusterResponse(
    Guid Id, Guid? ProjectId, string Name, string Endpoint, string Status, string? KubernetesVersion,
    DateTimeOffset? LastConnectedAtUtc, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);
public sealed record KubernetesSnapshotResponse(Guid Id, DateTimeOffset CapturedAtUtc, int NamespaceCount, int NodeCount, int PodCount, int DeploymentCount);

public static class KubernetesEndpoints
{
    public static IEndpointRouteBuilder MapKubernetesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/kubernetes")
            .RequireAuthorization(policy => policy.RequireRole("tenant-admin"));
        group.MapGet("/clusters", ListAsync);
        group.MapPost("/clusters", CreateAsync);
        group.MapPost("/clusters/{clusterId:guid}/credentials", RotateCredentialAsync);
        group.MapPost("/clusters/{clusterId:guid}/connection-test", TestConnectionAsync);
        group.MapGet("/clusters/{clusterId:guid}/inventory", InventoryAsync);
        group.MapGet("/clusters/{clusterId:guid}/snapshots", ListSnapshotsAsync);
        group.MapPost("/clusters/{clusterId:guid}/disable", DisableAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var rows = await db.KubernetesClusters.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Name)
            .Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(rows);
    }

    private static async Task<IResult> CreateAsync(
        CreateKubernetesClusterRequest request,
        ClaimsPrincipal principal,
        PlatformDbContext db,
        SecretVault vault,
        IKubernetesApiClient client,
        CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Provide a cluster name (1-120 characters)."] });
        if (!Uri.TryCreate(request.Endpoint?.Trim(), UriKind.Absolute, out var endpoint) ||
            endpoint.AbsoluteUri.Length > 500 || !client.IsEndpointAllowed(endpoint))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["endpoint"] = ["Use an HTTPS Kubernetes API endpoint on port 443 or 6443 whose hostname is allowlisted by the platform operator."] });
        if (string.IsNullOrWhiteSpace(request.BearerToken) || request.BearerToken.Length > 8192 ||
            request.BearerToken.Any(char.IsControl))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["bearerToken"] = ["Provide a valid bearer token (maximum 8192 characters)."] });
        if (request.ProjectId.HasValue && !await db.Projects.AnyAsync(
            x => x.Id == request.ProjectId.Value && x.TenantId == tenantId && x.Status == "active", token))
            return Results.NotFound();
        if (!vault.IsConfigured)
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Secret encryption is not configured.");
        if (await db.KubernetesClusters.AnyAsync(x => x.TenantId == tenantId && x.Name == name, token))
            return Results.Conflict(new { error = "A cluster with this name already exists in the tenant." });

        var clusterId = Guid.NewGuid();
        var secretId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var envelope = vault.Protect(tenantId, secretId, request.BearerToken);
        var secret = new PlatformSecret
        {
            Id = secretId, TenantId = tenantId, Name = $"kubernetes-{clusterId:N}",
            Ciphertext = envelope.Ciphertext, Nonce = envelope.Nonce,
            AuthenticationTag = envelope.AuthenticationTag, KeyVersion = envelope.KeyVersion,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var cluster = new PlatformKubernetesCluster
        {
            Id = clusterId, TenantId = tenantId, ProjectId = request.ProjectId, CredentialSecretId = secretId,
            Name = name, Endpoint = endpoint.GetLeftPart(UriPartial.Authority),
            Status = "configured", CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.Secrets.Add(secret);
        db.KubernetesClusters.Add(cluster);
        db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.registered", clusterId.ToString(), "success", now));
        await db.SaveChangesAsync(token);
        return Results.Created($"/api/kubernetes/clusters/{clusterId}", ToResponse(cluster));
    }

    private static async Task<IResult> RotateCredentialAsync(
        Guid clusterId, RotateKubernetesCredentialRequest request, ClaimsPrincipal principal,
        PlatformDbContext db, SecretVault vault, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(request.BearerToken) || request.BearerToken.Length > 8192 ||
            request.BearerToken.Any(char.IsControl))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["bearerToken"] = ["Provide a valid bearer token (maximum 8192 characters)."] });
        if (!vault.IsConfigured)
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Secret encryption is not configured.");
        var cluster = await db.KubernetesClusters.SingleOrDefaultAsync(
            x => x.Id == clusterId && x.TenantId == tenantId, token);
        if (cluster is null) return Results.NotFound();
        if (cluster.Status == "disabled") return Results.Conflict(new { error = "The cluster connection is disabled." });
        var secret = await db.Secrets.SingleOrDefaultAsync(
            x => x.Id == cluster.CredentialSecretId && x.TenantId == tenantId, token);
        if (secret is null) return Results.Problem(statusCode: 503, title: "The cluster credential is unavailable.");
        var envelope = vault.Protect(tenantId, secret.Id, request.BearerToken);
        secret.Ciphertext = envelope.Ciphertext;
        secret.Nonce = envelope.Nonce;
        secret.AuthenticationTag = envelope.AuthenticationTag;
        secret.KeyVersion = envelope.KeyVersion;
        secret.UpdatedAtUtc = DateTimeOffset.UtcNow;
        cluster.Status = "configured";
        cluster.UpdatedAtUtc = secret.UpdatedAtUtc;
        db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.credential-rotated", clusterId.ToString(), "success", cluster.UpdatedAtUtc));
        await db.SaveChangesAsync(token);
        return Results.Ok(ToResponse(cluster));
    }

    private static async Task<IResult> TestConnectionAsync(
        Guid clusterId, ClaimsPrincipal principal, PlatformDbContext db,
        SecretVault vault, IKubernetesApiClient client, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var cluster = await db.KubernetesClusters.SingleOrDefaultAsync(
            x => x.Id == clusterId && x.TenantId == tenantId, token);
        if (cluster is null) return Results.NotFound();
        if (cluster.Status == "disabled") return Results.Conflict(new { error = "The cluster connection is disabled." });
        if (!client.IsEndpointAllowed(new Uri(cluster.Endpoint)))
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The cluster endpoint is not allowlisted.");
        var secret = await db.Secrets.SingleOrDefaultAsync(
            x => x.Id == cluster.CredentialSecretId && x.TenantId == tenantId, token);
        if (secret is null) return Results.Problem(statusCode: 503, title: "The cluster credential is unavailable.");
        if (!vault.IsConfigured) return Results.Problem(statusCode: 503, title: "Secret encryption is not configured.");
        try
        {
            var bearer = vault.Unprotect(tenantId, secret.Id,
                new ProtectedSecret(secret.Ciphertext, secret.Nonce, secret.AuthenticationTag, secret.KeyVersion));
            var version = await client.TestConnectionAsync(new Uri(cluster.Endpoint), bearer, token);
            cluster.Status = "connected";
            cluster.KubernetesVersion = version.GitVersion;
            cluster.LastConnectedAtUtc = DateTimeOffset.UtcNow;
            cluster.UpdatedAtUtc = cluster.LastConnectedAtUtc.Value;
            db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.connection-tested", clusterId.ToString(), "success", cluster.UpdatedAtUtc));
            await db.SaveChangesAsync(token);
            return Results.Ok(new { clusterId, status = cluster.Status, version });
        }
        catch (KubernetesApiException)
        {
            cluster.Status = "connection-failed";
            cluster.UpdatedAtUtc = DateTimeOffset.UtcNow;
            db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.connection-tested", clusterId.ToString(), "failure", cluster.UpdatedAtUtc));
            await db.SaveChangesAsync(token);
            return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "The Kubernetes API rejected or could not authorize the connection.");
        }
        catch (HttpRequestException)
        {
            cluster.Status = "connection-failed";
            cluster.UpdatedAtUtc = DateTimeOffset.UtcNow;
            db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.connection-tested", clusterId.ToString(), "failure", cluster.UpdatedAtUtc));
            await db.SaveChangesAsync(token);
            return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "The Kubernetes API could not be reached.");
        }
        catch (TaskCanceledException) when (!token.IsCancellationRequested)
        {
            cluster.Status = "connection-failed";
            cluster.UpdatedAtUtc = DateTimeOffset.UtcNow;
            db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.connection-tested", clusterId.ToString(), "failure", cluster.UpdatedAtUtc));
            await db.SaveChangesAsync(token);
            return Results.Problem(statusCode: StatusCodes.Status504GatewayTimeout, title: "The Kubernetes API request timed out.");
        }
        catch (CryptographicException)
        {
            cluster.Status = "connection-failed";
            cluster.UpdatedAtUtc = DateTimeOffset.UtcNow;
            db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.connection-tested", clusterId.ToString(), "failure", cluster.UpdatedAtUtc));
            await db.SaveChangesAsync(token);
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The stored cluster credential could not be decrypted.");
        }
        catch (FormatException)
        {
            cluster.Status = "connection-failed";
            cluster.UpdatedAtUtc = DateTimeOffset.UtcNow;
            db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.connection-tested", clusterId.ToString(), "failure", cluster.UpdatedAtUtc));
            await db.SaveChangesAsync(token);
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The stored cluster credential envelope is invalid.");
        }
        catch (InvalidOperationException)
        {
            return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "The Kubernetes API response was invalid or exceeded the configured size limit.");
        }
        catch (JsonException)
        {
            cluster.Status = "connection-failed";
            cluster.UpdatedAtUtc = DateTimeOffset.UtcNow;
            db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.connection-tested", clusterId.ToString(), "failure", cluster.UpdatedAtUtc));
            await db.SaveChangesAsync(token);
            return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "The Kubernetes API returned an invalid response.");
        }
    }

    private static async Task<IResult> InventoryAsync(
        Guid clusterId, ClaimsPrincipal principal, PlatformDbContext db,
        SecretVault vault, IKubernetesApiClient client, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var cluster = await db.KubernetesClusters.SingleOrDefaultAsync(
            x => x.Id == clusterId && x.TenantId == tenantId && x.Status != "disabled", token);
        if (cluster is null) return Results.NotFound();
        var secret = await db.Secrets.SingleOrDefaultAsync(
            x => x.Id == cluster.CredentialSecretId && x.TenantId == tenantId, token);
        if (secret is null) return Results.Problem(statusCode: 503, title: "The cluster credential is unavailable.");
        if (!vault.IsConfigured) return Results.Problem(statusCode: 503, title: "Secret encryption is not configured.");
        if (!client.IsEndpointAllowed(new Uri(cluster.Endpoint)))
            return Results.Problem(statusCode: 503, title: "The cluster endpoint is not allowlisted.");

        try
        {
            var bearer = vault.Unprotect(tenantId, secret.Id,
                new ProtectedSecret(secret.Ciphertext, secret.Nonce, secret.AuthenticationTag, secret.KeyVersion));
            var inventory = await client.GetInventoryAsync(new Uri(cluster.Endpoint), bearer, token);
            var now = DateTimeOffset.UtcNow;
            cluster.Status = "connected";
            cluster.KubernetesVersion = inventory.Version.GitVersion;
            cluster.LastConnectedAtUtc = now;
            cluster.UpdatedAtUtc = now;
            var snapshot = new PlatformKubernetesInventorySnapshot
            {
                Id = Guid.NewGuid(), TenantId = tenantId, ClusterId = clusterId,
                InventoryJson = JsonSerializer.Serialize(inventory), CapturedAtUtc = now,
                NamespaceCount = inventory.Namespaces.Count, NodeCount = inventory.Nodes.Count,
                PodCount = inventory.Pods.Count, DeploymentCount = inventory.Deployments.Count
            };
            var expiredSnapshots = await db.KubernetesInventorySnapshots
                .Where(x => x.TenantId == tenantId && x.ClusterId == clusterId)
                .OrderByDescending(x => x.CapturedAtUtc)
                .Skip(49)
                .ToListAsync(token);
            db.KubernetesInventorySnapshots.RemoveRange(expiredSnapshots);
            db.KubernetesInventorySnapshots.Add(snapshot);
            db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.inventory-read", clusterId.ToString(), "success", now));
            await db.SaveChangesAsync(token);
            return Results.Ok(inventory);
        }
        catch (KubernetesApiException)
        {
            return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "The Kubernetes API rejected an inventory request. Check the service-account RBAC permissions.");
        }
        catch (HttpRequestException)
        {
            return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "The Kubernetes API could not be reached.");
        }
        catch (TaskCanceledException) when (!token.IsCancellationRequested)
        {
            return Results.Problem(statusCode: StatusCodes.Status504GatewayTimeout, title: "The Kubernetes API request timed out.");
        }
        catch (CryptographicException)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The stored cluster credential could not be decrypted.");
        }
        catch (JsonException)
        {
            return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "The Kubernetes API returned invalid inventory data.");
        }
        catch (FormatException)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The stored cluster credential envelope is invalid.");
        }
        catch (InvalidOperationException)
        {
            return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "The Kubernetes API response exceeded the configured size limit.");
        }
    }

    private static async Task<IResult> ListSnapshotsAsync(
        Guid clusterId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        if (!await db.KubernetesClusters.AnyAsync(x => x.Id == clusterId && x.TenantId == tenantId, token))
            return Results.NotFound();
        var snapshots = await db.KubernetesInventorySnapshots.AsNoTracking()
            .Where(x => x.ClusterId == clusterId && x.TenantId == tenantId)
            .OrderByDescending(x => x.CapturedAtUtc).Take(50).ToListAsync(token);
        var rows = snapshots.Select(x => new KubernetesSnapshotResponse(
            x.Id, x.CapturedAtUtc, x.NamespaceCount, x.NodeCount, x.PodCount, x.DeploymentCount));
        return Results.Ok(rows);
    }

    private static async Task<IResult> DisableAsync(
        Guid clusterId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryTenant(principal, out var tenantId)) return Results.Unauthorized();
        var cluster = await db.KubernetesClusters.SingleOrDefaultAsync(
            x => x.Id == clusterId && x.TenantId == tenantId, token);
        if (cluster is null) return Results.NotFound();
        cluster.Status = "disabled";
        cluster.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit(principal, tenantId, "kubernetes.cluster.disabled", clusterId.ToString(), "success", cluster.UpdatedAtUtc));
        await db.SaveChangesAsync(token);
        return Results.Ok(ToResponse(cluster));
    }

    private static KubernetesClusterResponse ToResponse(PlatformKubernetesCluster x) =>
        new(x.Id, x.ProjectId, x.Name, x.Endpoint, x.Status, x.KubernetesVersion,
            x.LastConnectedAtUtc, x.CreatedAtUtc, x.UpdatedAtUtc);

    private static PlatformAuditEvent Audit(
        ClaimsPrincipal principal, Guid tenantId, string action, string target, string outcome, DateTimeOffset now)
    {
        Guid? actor = Guid.TryParse(principal.FindFirstValue("sub"), out var actorId) ? actorId : null;
        return new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = actor,
            Action = action, Target = target, Outcome = outcome, CreatedAtUtc = now
        };
    }

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) =>
        Guid.TryParse(principal.FindFirstValue("tenant_id"), out tenantId);
}
