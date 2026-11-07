using System.Security.Claims;
using EngineeringProducts.Api.Artifacts.Domain;
using EngineeringProducts.Api.Artifacts.Storage;
using EngineeringProducts.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Artifacts.Api;

public sealed record ArtifactResponse(Guid Id, string Name, string Version, string ContentType, string Sha256, long ByteLength, DateTimeOffset CreatedAtUtc);

public static class ArtifactEndpoints
{
    private const long MaximumUploadBytes = 100L * 1024 * 1024;

    public static IEndpointRouteBuilder MapArtifactEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/artifacts").RequireAuthorization(policy => policy.RequireRole("tenant-admin"));
        group.MapGet("/", ListAsync);
        group.MapPost("/", UploadAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaximumUploadBytes + 1024 * 1024))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaximumUploadBytes + 1024 * 1024 });
        group.MapGet("/{artifactId:guid}/download", DownloadAsync);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var rows = await db.Artifacts.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(rows);
    }

    private static async Task<IResult> UploadAsync(HttpRequest request, ClaimsPrincipal principal, PlatformDbContext db,
        IPlatformArtifactStore store, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subject)) return Results.Unauthorized();
        if (!request.HasFormContentType) return Results.BadRequest(new { error = "Upload must use multipart/form-data." });
        IFormCollection form;
        try { form = await request.ReadFormAsync(token); }
        catch (InvalidDataException) { return Results.BadRequest(new { error = "Multipart upload is malformed or exceeds limits." }); }
        var file = form.Files.GetFile("file");
        var name = form["name"].ToString().Trim();
        var version = form["version"].ToString().Trim();
        if (file is null || form.Files.Count != 1 || string.IsNullOrWhiteSpace(name) || name.Length > 160 ||
            name.Contains('/') || name.Contains((char)92) || name.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(version) || version.Length > 80 ||
            version.Contains('/') || version.Contains((char)92) || version.Any(char.IsControl))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["artifact"] = ["Provide one file, a name (1-160 characters), and a version (1-80 characters)."] });
        if (file.Length is <= 0 or > MaximumUploadBytes)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        if (await db.Artifacts.AnyAsync(x => x.TenantId == tenantId && x.Name == name && x.Version == version, token))
            return Results.Conflict(new { error = "This artifact version already exists in the tenant." });

        var id = Guid.NewGuid();
        StoredPlatformArtifact stored;
        await using (var stream = file.OpenReadStream())
        {
            try { stored = await store.StoreAsync(id, stream, MaximumUploadBytes, token); }
            catch (InvalidDataException exception) { return Results.BadRequest(new { error = exception.Message }); }
        }

        var artifact = new PlatformArtifact
        {
            Id = id, TenantId = tenantId, Name = name, Version = version,
            ContentType = "application/octet-stream",
            Sha256 = stored.Sha256, ByteLength = stored.ByteLength, StorageKey = stored.StorageKey,
            CreatedBySubjectId = subject, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.Artifacts.Add(artifact);
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException)
        {
            await store.DeleteAsync(id, CancellationToken.None);
            return Results.Conflict(new { error = "This artifact version already exists in the tenant." });
        }
        return Results.Created($"/api/artifacts/{id}", ToResponse(artifact));
    }

    private static async Task<IResult> DownloadAsync(Guid artifactId, ClaimsPrincipal principal, PlatformDbContext db,
        IPlatformArtifactStore store, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var artifact = await db.Artifacts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == artifactId && x.TenantId == tenantId, token);
        if (artifact is null) return Results.NotFound();
        await using (var verificationStream = await store.OpenReadAsync(artifactId, token))
        {
            var actualHash = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(verificationStream, token)).ToLowerInvariant();
            if (!string.Equals(actualHash, artifact.Sha256, StringComparison.OrdinalIgnoreCase))
                return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Artifact integrity verification failed.");
        }
        var stream = await store.OpenReadAsync(artifactId, token);
        return Results.File(stream, "application/octet-stream", $"{artifact.Name}-{artifact.Version}");
    }

    private static ArtifactResponse ToResponse(PlatformArtifact x) =>
        new(x.Id, x.Name, x.Version, x.ContentType, x.Sha256, x.ByteLength, x.CreatedAtUtc);

    private static bool TryContext(ClaimsPrincipal principal, out Guid tenantId, out string subject)
    {
        subject = principal.FindFirstValue("sub") ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue("tenant_id"), out tenantId) && !string.IsNullOrWhiteSpace(subject);
    }
}