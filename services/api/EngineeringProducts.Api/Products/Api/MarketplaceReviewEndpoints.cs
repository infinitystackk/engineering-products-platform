using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Globalization;
using System.Text.Json;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Products.Application;
using EngineeringProducts.Api.Products.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;

namespace EngineeringProducts.Api.Products.Api;

public sealed record ReviewCommentRequest(string? Comment);
public sealed record ReviewQueueItem(
    Guid ReleaseId,
    string Slug,
    string Name,
    string Description,
    string Category,
    string Summary,
    string Version,
    int PriceMinorUnits,
    string Currency,
    string Sha256,
    string PackageFileName,
    string Status,
    DateTimeOffset SubmittedAtUtc,
    string ArchiveValidation,
    string MalwareScanStatus,
    string TestEvidenceStatus,
    JsonElement Metadata);
public sealed record ReviewDecisionResponse(
    Guid Id,
    string Action,
    string Comment,
    Guid ReviewerUserId,
    string ReviewerName,
    DateTimeOffset CreatedAtUtc);

public static class MarketplaceReviewEndpoints
{
    public static IEndpointRouteBuilder MapMarketplaceReviewEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/marketplace/reviews")
            .RequireAuthorization()
            .RequireRateLimiting("marketplace-write");

        group.MapGet("", async (string? status, ClaimsPrincipal principal, IConfiguration configuration,
            PlatformDbContext db, CancellationToken token) =>
        {
            if (await GetReviewerAsync(principal, configuration, db, token) is null) return Results.Forbid();
            var selectedStatus = string.IsNullOrWhiteSpace(status) ? "pending-review" : status.Trim();
            if (selectedStatus is not ("pending-review" or "changes-requested" or "rejected" or "approved"))
                return Results.BadRequest(new { error = "Unsupported review status." });

            var rows = await (
                from release in db.ProductReleases.AsNoTracking()
                join product in db.Products.AsNoTracking() on release.ProductId equals product.Id
                join listing in db.CatalogueListings.AsNoTracking() on product.Id equals listing.ProductId
                where release.Status == selectedStatus
                orderby release.CreatedAtUtc
                select new { release, product, listing }
            ).ToListAsync(token);

            var results = rows.Select(row => ToQueueItem(row.release, row.product, row.listing)).ToArray();
            return Results.Ok(results);
        }).WithName("GetMarketplaceReviewQueue");

        group.MapGet("/{releaseId:guid}/history", async (Guid releaseId, ClaimsPrincipal principal,
            IConfiguration configuration, PlatformDbContext db, CancellationToken token) =>
        {
            if (await GetReviewerAsync(principal, configuration, db, token) is null) return Results.Forbid();
            if (!await db.ProductReleases.AnyAsync(x => x.Id == releaseId, token)) return Results.NotFound();
            var history = await (
                from decision in db.ProductReviewDecisions.AsNoTracking()
                join reviewer in db.Users.AsNoTracking() on decision.ReviewerUserId equals reviewer.Id
                where decision.ProductReleaseId == releaseId
                orderby decision.CreatedAtUtc descending
                select new ReviewDecisionResponse(decision.Id, decision.Action, decision.Comment,
                    reviewer.Id, reviewer.DisplayName, decision.CreatedAtUtc)
            ).ToListAsync(token);
            return Results.Ok(history);
        }).WithName("GetMarketplaceReviewHistory");

        group.MapPost("/{releaseId:guid}/approve", async (Guid releaseId, ReviewCommentRequest request,
            ClaimsPrincipal principal, IConfiguration configuration, PlatformDbContext db,
            IWebHostEnvironment environment, CancellationToken token) =>
            await DecideAsync("approved", releaseId, request, principal, configuration, db, environment, token))
            .WithName("ApproveMarketplaceRelease");

        group.MapPost("/{releaseId:guid}/reject", async (Guid releaseId, ReviewCommentRequest request,
            ClaimsPrincipal principal, IConfiguration configuration, PlatformDbContext db,
            IWebHostEnvironment environment, CancellationToken token) =>
            await DecideAsync("rejected", releaseId, request, principal, configuration, db, environment, token))
            .WithName("RejectMarketplaceRelease");

        group.MapPost("/{releaseId:guid}/request-changes", async (Guid releaseId, ReviewCommentRequest request,
            ClaimsPrincipal principal, IConfiguration configuration, PlatformDbContext db,
            IWebHostEnvironment environment, CancellationToken token) =>
            await DecideAsync("changes-requested", releaseId, request, principal, configuration, db, environment, token))
            .WithName("RequestMarketplaceCorrections");

        endpoints.MapGet("/api/marketplace/releases/approved", async (ClaimsPrincipal principal,
            IConfiguration configuration, PlatformDbContext db, CancellationToken token) =>
        {
            if (await GetConfiguredUserAsync(principal, configuration, db, "Marketplace:PublisherUserIds", token) is null)
                return Results.Forbid();
            var rows = await (
                from release in db.ProductReleases.AsNoTracking()
                join product in db.Products.AsNoTracking() on release.ProductId equals product.Id
                join listing in db.CatalogueListings.AsNoTracking() on product.Id equals listing.ProductId
                where release.Status == "approved"
                orderby release.CreatedAtUtc descending
                select new { release, product, listing }
            ).Take(100).ToListAsync(token);
            return Results.Ok(rows.Select(row => ToQueueItem(row.release, row.product, row.listing)));
        }).RequireAuthorization();

        endpoints.MapPost("/api/marketplace/releases/{releaseId:guid}/publish", async (Guid releaseId,
            ClaimsPrincipal principal, IConfiguration configuration, PlatformDbContext db,
            IWebHostEnvironment environment, CancellationToken token) =>
        {
            var publisher = await GetConfiguredUserAsync(principal, configuration, db, "Marketplace:PublisherUserIds", token);
            if (publisher is null) return Results.Forbid();
            var release = await db.ProductReleases.SingleOrDefaultAsync(x => x.Id == releaseId, token);
            if (release is null) return Results.NotFound();
            if (release.Status != "approved") return Results.Conflict(new { error = "Only an approved release can be published." });
            var product = await db.Products.SingleAsync(x => x.Id == release.ProductId, token);
            if (product.OwnerUserId == publisher.Id || product.OwnerTenantId == publisher.TenantId)
                return Results.Forbid();
            var approverUserId = await db.ProductReviewDecisions.AsNoTracking()
                .Where(x => x.ProductReleaseId == releaseId && x.Action == "approved")
                .Select(x => (Guid?)x.ReviewerUserId).SingleOrDefaultAsync(token);
            if (approverUserId is null || approverUserId == publisher.Id)
                return Results.Forbid();
            if (!HasCompleteEvidence(release.ManifestJson, release.ArtifactSha256,
                environment.IsDevelopment() && configuration.GetValue<bool>("Marketplace:AllowDemoFixtureEvidence"),
                out var evidenceError))
                return Results.Conflict(new { error = evidenceError });

            var artifactPath = release.ArtifactRelativePath;
            var artifact = ProductArtifactStorage.Resolve(configuration, environment, artifactPath);
            if (artifactPath is null || artifact is null || !await ProductArtifactStorage.VerifySha256Async(artifact, release.ArtifactSha256, token))
                return Results.Conflict(new { error = "The associated package is unavailable or its checksum does not match." });
            var validatedPath = $"validated-artifacts/{release.Id:N}.zip";
            await ProductArtifactStorage.PromoteAsync(configuration, environment, artifactPath,
                validatedPath, "validated", token);
            release.ArtifactRelativePath = validatedPath;

            var listing = await db.CatalogueListings.SingleOrDefaultAsync(x => x.ProductId == release.ProductId, token);
            if (listing is null) return Results.Conflict(new { error = "The release has no catalogue listing." });
            var publishedPath = $"delivery-products/{product.Slug}-{release.Version}.zip";
            await ProductArtifactStorage.PromoteAsync(configuration, environment, release.ArtifactRelativePath,
                publishedPath, "published", token);
            var now = DateTimeOffset.UtcNow;
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            release.Status = "published";
            release.ArtifactRelativePath = publishedPath;
            release.PublishedAtUtc = now;
            listing.IsPublished = true;
            listing.UpdatedAtUtc = now;
            AddDecision(db, release.Id, publisher, "published", "Published after separate review approval.", now);
            AddAudit(db, publisher, "marketplace.release.published", product.Slug, now);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Results.Ok(new { releaseId, status = release.Status, listing.IsPublished, release.PublishedAtUtc });
        }).RequireAuthorization()
            .RequireRateLimiting("marketplace-write")
            .WithName("PublishApprovedMarketplaceRelease");

        return endpoints;
    }

    private static async Task<IResult> DecideAsync(string action, Guid releaseId, ReviewCommentRequest request,
        ClaimsPrincipal principal, IConfiguration configuration, PlatformDbContext db,
        IWebHostEnvironment environment, CancellationToken token)
    {
        var reviewer = await GetReviewerAsync(principal, configuration, db, token);
        if (reviewer is null) return Results.Forbid();
        var comment = request.Comment?.Trim() ?? string.Empty;
        if (action != "approved" && (comment.Length is < 5 or > 2000))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["comment"] = ["Provide a review reason between 5 and 2000 characters."] });
        if (action == "approved" && comment.Length > 2000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["comment"] = ["Review notes must not exceed 2000 characters."] });

        var release = await db.ProductReleases.SingleOrDefaultAsync(x => x.Id == releaseId, token);
        if (release is null) return Results.NotFound();
        if (release.Status is not ("pending-review" or "changes-requested"))
            return Results.Conflict(new { error = "This release is not awaiting review." });
        var product = await db.Products.SingleAsync(x => x.Id == release.ProductId, token);
        if (product.OwnerUserId == reviewer.Id || product.OwnerTenantId == reviewer.TenantId)
            return Results.Forbid();
        if (action == "approved" && !HasCompleteEvidence(release.ManifestJson, release.ArtifactSha256,
                environment.IsDevelopment() && configuration.GetValue<bool>("Marketplace:AllowDemoFixtureEvidence"),
                out var evidenceError))
            return Results.Conflict(new { error = evidenceError });
        if (action == "approved")
        {
            var artifactPath = release.ArtifactRelativePath;
            var artifact = ProductArtifactStorage.Resolve(configuration, environment, artifactPath);
            if (artifactPath is null || artifact is null || !await ProductArtifactStorage.VerifySha256Async(artifact, release.ArtifactSha256, token))
                return Results.Conflict(new { error = "The associated package is unavailable or its checksum does not match." });
            var validatedPath = $"validated-artifacts/{release.Id:N}.zip";
            await ProductArtifactStorage.PromoteAsync(configuration, environment, artifactPath,
                validatedPath, "validated", token);
            release.ArtifactRelativePath = validatedPath;
        }

        var now = DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        release.Status = action;
        AddDecision(db, release.Id, reviewer, action, comment, now);
        AddAudit(db, reviewer, $"marketplace.release.{action}", product.Slug, now);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return Results.Ok(new { releaseId, status = release.Status, reviewerUserId = reviewer.Id, createdAtUtc = now });
    }

    private static ReviewQueueItem ToQueueItem(ProductRelease release, ProductRecord product, CatalogueListing listing)
    {
        using var document = JsonDocument.Parse(release.ManifestJson);
        var root = document.RootElement;
        var security = root.TryGetProperty("security", out var securityElement) ? securityElement : default;
        var tests = root.TryGetProperty("testEvidence", out var testsElement) ? testsElement : default;
        var archiveStatus = ReadString(security, "archiveValidation") ?? "unknown";
        var malwareStatus = ReadString(security, "malwareScanStatus") ?? "not-scanned";
        var testStatus = ReadString(tests, "status") ?? "not-recorded";
        var submittedProduct = root.TryGetProperty("product", out var productElement) ? productElement : root;
        var fileName = ReadString(submittedProduct, "artifactFileName") ??
            Path.GetFileName(release.ArtifactRelativePath ?? string.Empty);
        return new ReviewQueueItem(release.Id, product.Slug, product.Name, product.Description,
            listing.Category, listing.Summary, release.Version, listing.PriceMinorUnits, listing.Currency,
            release.ArtifactSha256, fileName, release.Status, release.CreatedAtUtc, archiveStatus,
            malwareStatus, testStatus, root.Clone());
    }

    private static bool HasCompleteEvidence(string manifestJson, string artifactSha256, bool allowDemoFixture, out string error)
    {
        using var document = JsonDocument.Parse(manifestJson);
        var root = document.RootElement;
        var security = root.TryGetProperty("security", out var securityElement) ? securityElement : default;
        var tests = root.TryGetProperty("testEvidence", out var testsElement) ? testsElement : default;
        if (ReadString(security, "archiveValidation") != "passed")
        {
            error = "Bounded archive validation has not passed.";
            return false;
        }
        if (allowDemoFixture && ReadString(security, "malwareScanStatus") == "scanner-unavailable" &&
            security.TryGetProperty("demoFixtureEvidence", out var fixture) &&
            ReadString(fixture, "kind") == "bundled-documentation-fixture" &&
            string.Equals(ReadString(fixture, "sha256"), artifactSha256, StringComparison.OrdinalIgnoreCase) &&
            DateTimeOffset.TryParse(ReadString(fixture, "checkedAtUtc"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var checkedAt) &&
            checkedAt >= DateTimeOffset.UtcNow.AddDays(-1) && checkedAt <= DateTimeOffset.UtcNow.AddMinutes(5) &&
            ReadString(tests, "status") == "passed" &&
            string.Equals(ReadString(tests, "sha256"), artifactSha256, StringComparison.OrdinalIgnoreCase))
        {
            error = string.Empty;
            return true;
        }

        var malware = ReadString(security, "malwareScanStatus");
        if (malware is not ("passed" or "clean"))
        {
            error = "A configured malware scan must pass before approval or publication.";
            return false;
        }
        if (!security.TryGetProperty("malwareScanEvidence", out var scanEvidence) ||
            !HasFreshHashBoundClamEvidence(scanEvidence, artifactSha256))
        {
            error = "A fresh ClamAV scan bound to the exact package checksum is required before approval or publication.";
            return false;
        }
        if (ReadString(tests, "status") != "passed")
        {
            error = "Passing test evidence is not recorded for this release.";
            return false;
        }
        error = string.Empty;
        return true;
    }

    private static bool HasFreshHashBoundClamEvidence(JsonElement scanEvidence, string artifactSha256)
    {
        if (scanEvidence.ValueKind != JsonValueKind.Object ||
            ReadString(scanEvidence, "scanner") != "ClamAV" ||
            !scanEvidence.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return false;
        var now = DateTimeOffset.UtcNow;
        foreach (var target in results.EnumerateArray())
        {
            if (ReadString(target, "status") != "PASSED" ||
                !target.TryGetProperty("evidence", out var evidence) || evidence.ValueKind != JsonValueKind.Object ||
                !string.Equals(ReadString(evidence, "sha256"), artifactSha256, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(ReadString(evidence, "sha256AfterScan"), artifactSha256, StringComparison.OrdinalIgnoreCase))
                continue;
            var version = ReadString(evidence, "version");
            var signatureText = ReadString(evidence, "signatureDateUtc");
            var scanText = ReadString(evidence, "scanTimestampUtc");
            if (version is null || !version.StartsWith("ClamAV ", StringComparison.Ordinal) ||
                !DateTimeOffset.TryParse(signatureText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var signatureDate) ||
                !DateTimeOffset.TryParse(scanText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var scanDate))
                continue;
            if (signatureDate <= now.AddMinutes(10) && signatureDate >= now.AddDays(-7) &&
                scanDate <= now.AddMinutes(10) && scanDate >= now.AddDays(-7) && signatureDate <= scanDate.AddMinutes(10))
                return true;
        }
        return false;
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static async Task<PlatformUser?> GetReviewerAsync(ClaimsPrincipal principal, IConfiguration configuration,
        PlatformDbContext db, CancellationToken token) =>
        await GetConfiguredUserAsync(principal, configuration, db, "Marketplace:ReviewerUserIds", token);

    private static async Task<PlatformUser?> GetConfiguredUserAsync(ClaimsPrincipal principal, IConfiguration configuration,
        PlatformDbContext db, string configPath, CancellationToken token)
    {
        if (!Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)) return null;
        var allowed = configuration.GetSection(configPath).GetChildren()
            .Select(child => child.Value)
            .Any(value => Guid.TryParse(value, out var configuredId) && configuredId == userId);
        if (!allowed) return null;
        if (!Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out var tenantId)) return null;
        return await db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.TenantId == tenantId, token);
    }

    private static void AddDecision(PlatformDbContext db, Guid releaseId, PlatformUser actor,
        string action, string comment, DateTimeOffset createdAtUtc) =>
        db.ProductReviewDecisions.Add(new ProductReviewDecision
        {
            Id = Guid.NewGuid(), ProductReleaseId = releaseId, ReviewerUserId = actor.Id,
            Action = action, Comment = comment, CreatedAtUtc = createdAtUtc
        });

    private static void AddAudit(PlatformDbContext db, PlatformUser actor, string action,
        string target, DateTimeOffset createdAtUtc) =>
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), TenantId = actor.TenantId, ActorUserId = actor.Id,
            Action = action, Target = target.Length > 160 ? target[..160] : target,
            Outcome = "succeeded", CreatedAtUtc = createdAtUtc
        });
}
