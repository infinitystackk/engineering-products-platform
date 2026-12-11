using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Products.Application;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Products.Factory;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;

namespace EngineeringProducts.Api.Products.Api;

public sealed record ProductDraftRequest(string? Slug, string? Name, string? Description, string? Category,
    string? Summary, int PriceMinorUnits, string? Currency);
public sealed record OwnerProductResponse(Guid ProductId, string Slug, string Name, string Description,
    string Category, string Summary, int PriceMinorUnits, string Currency, string Status,
    IReadOnlyList<OwnerReleaseResponse> Releases);
public sealed record OwnerReleaseResponse(Guid ReleaseId, string Version, string Status, string Sha256,
    string PackageFileName, DateTimeOffset CreatedAtUtc, IReadOnlyList<OwnerDecisionResponse> Decisions);
public sealed record OwnerDecisionResponse(string Action, string Comment, string ReviewerName, DateTimeOffset CreatedAtUtc);

public static partial class MarketplaceOwnerEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public static IEndpointRouteBuilder MapMarketplaceOwnerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/marketplace/owner/products")
            .RequireAuthorization()
            .RequireRateLimiting("marketplace-write");

        group.MapGet("/csrf-token", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { requestToken = tokens.RequestToken });
        }).WithName("GetMarketplaceOwnerCsrfToken");

        group.MapGet("", async (ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token) =>
        {
            var owner = await GetOwnerAsync(principal, db, token);
            if (owner is null) return Results.Forbid();
            var products = await db.Products.AsNoTracking().Where(x => x.OwnerTenantId == owner.TenantId)
                .OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(token);
            var result = new List<OwnerProductResponse>(products.Count);
            foreach (var product in products)
                result.Add(await ToOwnerResponseAsync(product, db, token));
            return Results.Ok(result);
        }).WithName("ListOwnedMarketplaceProducts");

        group.MapGet("/{productId:guid}", async (Guid productId, ClaimsPrincipal principal,
            PlatformDbContext db, CancellationToken token) =>
        {
            var owner = await GetOwnerAsync(principal, db, token);
            if (owner is null) return Results.Forbid();
            var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(
                x => x.Id == productId && x.OwnerTenantId == owner.TenantId, token);
            return product is null ? Results.NotFound() : Results.Ok(await ToOwnerResponseAsync(product, db, token));
        }).WithName("GetOwnedMarketplaceProduct");

        group.MapPost("", async (ProductDraftRequest request, ClaimsPrincipal principal,
            PlatformDbContext db, CancellationToken token) =>
        {
            var owner = await GetOwnerAsync(principal, db, token);
            if (owner is null) return Results.Forbid();
            var errors = ValidateDraft(request, true);
            if (errors.Count > 0) return Results.ValidationProblem(errors);
            var slug = request.Slug!.Trim();
            if (await db.Products.AnyAsync(x => x.Slug == slug, token))
                return Results.Conflict(new { error = "A product already uses this slug." });

            var now = DateTimeOffset.UtcNow;
            var product = new ProductRecord
            {
                Id = Guid.NewGuid(), Slug = slug, Name = request.Name!.Trim(),
                Description = request.Description!.Trim(), OwnerTenantId = owner.TenantId,
                OwnerUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            var listing = new CatalogueListing
            {
                Id = Guid.NewGuid(), ProductId = product.Id, Category = request.Category!.Trim(),
                Summary = request.Summary!.Trim(), PriceMinorUnits = request.PriceMinorUnits,
                Currency = request.Currency!.Trim().ToUpperInvariant(), IsPublished = false, SortOrder = 100,
                CreatedAtUtc = now, UpdatedAtUtc = now
            };
            db.Products.Add(product);
            db.CatalogueListings.Add(listing);
            AddAudit(db, owner, "marketplace.owner.product-created", slug, now);
            await db.SaveChangesAsync(token);
            return Results.Created($"/api/marketplace/owner/products/{product.Id}",
                await ToOwnerResponseAsync(product, db, token));
        }).WithName("CreateOwnedMarketplaceProduct");

        group.MapPut("/{productId:guid}", async (Guid productId, ProductDraftRequest request,
            ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token) =>
        {
            var owner = await GetOwnerAsync(principal, db, token);
            if (owner is null) return Results.Forbid();
            var errors = ValidateDraft(request, true);
            if (errors.Count > 0) return Results.ValidationProblem(errors);
            var product = await db.Products.SingleOrDefaultAsync(
                x => x.Id == productId && x.OwnerTenantId == owner.TenantId, token);
            if (product is null) return Results.NotFound();
            var listing = await db.CatalogueListings.SingleOrDefaultAsync(x => x.ProductId == productId, token);
            if (listing is null) return Results.Conflict(new { error = "The draft catalogue metadata is unavailable." });
            if (listing.IsPublished || await db.ProductReleases.AnyAsync(x => x.ProductId == productId &&
                (x.Status == "pending-review" || x.Status == "approved" || x.Status == "published"), token))
                return Results.Conflict(new { error = "Metadata is locked while a release is under review or published. Submit a new version first." });
            if (await db.ProductReleases.AnyAsync(x => x.ProductId == productId, token) &&
                !string.Equals(product.Slug, request.Slug!.Trim(), StringComparison.Ordinal))
                return Results.Conflict(new { error = "A product slug cannot change after its first release." });
            if (!string.Equals(product.Slug, request.Slug!.Trim(), StringComparison.Ordinal) &&
                await db.Products.AnyAsync(x => x.Slug == request.Slug!.Trim(), token))
                return Results.Conflict(new { error = "A product already uses this slug." });

            product.Slug = request.Slug!.Trim();
            product.Name = request.Name!.Trim();
            product.Description = request.Description!.Trim();
            listing.Category = request.Category!.Trim();
            listing.Summary = request.Summary!.Trim();
            listing.PriceMinorUnits = request.PriceMinorUnits;
            listing.Currency = request.Currency!.Trim().ToUpperInvariant();
            product.UpdatedAtUtc = listing.UpdatedAtUtc = DateTimeOffset.UtcNow;
            AddAudit(db, owner, "marketplace.owner.product-updated", product.Slug, product.UpdatedAtUtc);
            await db.SaveChangesAsync(token);
            return Results.Ok(await ToOwnerResponseAsync(product, db, token));
        }).WithName("UpdateOwnedMarketplaceProduct");

        group.MapPost("/{productId:guid}/releases", UploadReleaseAsync)
            .WithName("UploadOwnedMarketplaceRelease")
            .WithMetadata(new RequestSizeLimitAttribute(110L * 1024 * 1024));

        group.MapPost("/{productId:guid}/releases/{releaseId:guid}/submit", SubmitReleaseAsync)
            .WithName("SubmitOwnedMarketplaceRelease");

        return endpoints;
    }

    private static async Task<IResult> UploadReleaseAsync(Guid productId, [FromForm] string manifestJson,
        [FromForm] IFormFile package,
        ClaimsPrincipal principal, IConfiguration configuration, IWebHostEnvironment environment,
        ProductPackageInspector inspector, IClamAvScanner malwareScanner, PlatformDbContext db, CancellationToken token)
    {
        var owner = await GetOwnerAsync(principal, db, token);
        if (owner is null) return Results.Forbid();
        var product = await db.Products.SingleOrDefaultAsync(
            x => x.Id == productId && x.OwnerTenantId == owner.TenantId, token);
        if (product is null) return Results.NotFound();
        if (package is null || package.Length is <= 0 or > 100L * 1024 * 1024)
            return Results.BadRequest(new { error = "Upload must be a non-empty ZIP of at most 100 MiB." });

        ProductManifest? manifest;
        try { manifest = JsonSerializer.Deserialize<ProductManifest>(manifestJson, JsonOptions); }
        catch (JsonException) { return Results.BadRequest(new { error = "Manifest JSON is invalid." }); }
        if (manifest is null) return Results.BadRequest(new { error = "A product manifest is required." });
        if (manifest.PackageFormat != "zip" || manifest.ProductSlug != product.Slug)
            return Results.BadRequest(new { error = "The manifest must describe this product and use ZIP format." });
        if (await db.ProductReleases.AnyAsync(x => x.ProductId == productId && x.Version == manifest.Version, token))
            return Results.Conflict(new { error = "This product version already exists and is immutable." });

        ProductPackageInspectionResult inspection;
        await using (var input = package.OpenReadStream())
            inspection = await inspector.InspectAsync(manifest, input, token);
        if (!inspection.IsValid)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["package"] = inspection.Errors.ToArray() });

        MalwareScanEvidence scan;
        await using (var input = package.OpenReadStream())
            scan = await malwareScanner.ScanAsync(input, token);
        if (scan.Status == MalwareScanStatus.Infected)
            return Results.UnprocessableEntity(new { error = "ClamAV detected malware; the package was rejected and not stored." });
        if (scan.Status != MalwareScanStatus.Clean || scan.Sha256 is null || scan.Sha256AfterScan is null ||
            !string.Equals(scan.Sha256, inspection.ActualSha256, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(scan.Sha256AfterScan, inspection.ActualSha256, StringComparison.OrdinalIgnoreCase) ||
            scan.Version is null || scan.SignatureDateUtc is null || scan.ScanTimestampUtc is null)
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "A fresh, checksum-bound ClamAV scan is unavailable.");

        string relativePath;
        try
        {
            await using var input = package.OpenReadStream();
            relativePath = await ProductArtifactStorage.StoreOwnerUploadAsync(configuration, environment,
                owner.TenantId, productId, input, token);
        }
        catch (IOException)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Private artifact storage is unavailable.");
        }

        try
        {
            var now = DateTimeOffset.UtcNow;
            var release = new ProductRelease
            {
                Id = Guid.NewGuid(), ProductId = productId, Version = manifest.Version,
                ManifestJson = JsonSerializer.Serialize(new
                {
                    product = manifest,
                    security = new
                    {
                        archiveValidation = "passed", malwareScanStatus = "passed",
                        malwareScanEvidence = new
                        {
                            scanner = "ClamAV",
                            results = new[] { new { status = "PASSED", evidence = new
                            {
                                sha256 = scan.Sha256, sha256AfterScan = scan.Sha256AfterScan,
                                version = scan.Version, signatureDateUtc = scan.SignatureDateUtc,
                                scanTimestampUtc = scan.ScanTimestampUtc
                            } } }
                        }
                    },
                    testEvidence = new { status = "not-recorded" }
                }, JsonOptions),
                ArtifactSha256 = inspection.ActualSha256, ArtifactRelativePath = relativePath,
                Status = "draft", CreatedAtUtc = now
            };
            db.ProductReleases.Add(release);
            product.UpdatedAtUtc = now;
            AddAudit(db, owner, "marketplace.owner.release-uploaded", $"{product.Slug}@{release.Version}", now);
            await db.SaveChangesAsync(token);
            return Results.Created($"/api/marketplace/owner/products/{productId}/releases/{release.Id}",
                new { releaseId = release.Id, release.Version, release.Status, release.ArtifactSha256,
                    archiveValidation = "passed", malwareScanStatus = "passed", malwareScanEvidence = scan });
        }
        catch
        {
            ProductArtifactStorage.DeleteOwnerUpload(configuration, environment, relativePath);
            throw;
        }
    }

    private static async Task<IResult> SubmitReleaseAsync(Guid productId, Guid releaseId,
        ClaimsPrincipal principal, IConfiguration configuration, IWebHostEnvironment environment,
        PlatformDbContext db, CancellationToken token)
    {
        var owner = await GetOwnerAsync(principal, db, token);
        if (owner is null) return Results.Forbid();
        var product = await db.Products.SingleOrDefaultAsync(
            x => x.Id == productId && x.OwnerTenantId == owner.TenantId, token);
        if (product is null) return Results.NotFound();
        var release = await db.ProductReleases.SingleOrDefaultAsync(
            x => x.Id == releaseId && x.ProductId == productId, token);
        if (release is null) return Results.NotFound();
        if (release.Status is not ("draft" or "changes-requested"))
            return Results.Conflict(new { error = "Only a draft or changes-requested release can be submitted." });
        if (!await db.CatalogueListings.AnyAsync(x => x.ProductId == productId, token))
            return Results.Conflict(new { error = "Catalogue pricing and metadata are required before submission." });
        var artifact = ProductArtifactStorage.Resolve(configuration, environment, release.ArtifactRelativePath);
        if (artifact is null || !await ProductArtifactStorage.VerifySha256Async(artifact, release.ArtifactSha256, token))
            return Results.Conflict(new { error = "The release package is missing or its checksum no longer matches." });
        await ProductArtifactStorage.SetStageAsync(configuration, environment, release.ArtifactRelativePath,
            "pending-review", token);
        release.Status = "pending-review";
        var now = DateTimeOffset.UtcNow;
        product.UpdatedAtUtc = now;
        AddAudit(db, owner, "marketplace.owner.release-submitted", $"{product.Slug}@{release.Version}", now);
        await db.SaveChangesAsync(token);
        return Results.Ok(new { releaseId, status = release.Status, submittedAtUtc = now });
    }

    private static async Task<PlatformUser?> GetOwnerAsync(ClaimsPrincipal principal, PlatformDbContext db,
        CancellationToken token)
    {
        if (!string.Equals(principal.FindFirstValue(JwtSessionIssuer.TenantRoleClaim), "tenant-admin", StringComparison.Ordinal))
            return null;
        if (!Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId) ||
            !Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out var tenantId)) return null;
        return await db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.TenantId == tenantId && x.TenantRole == "tenant-admin", token);
    }

    private static Dictionary<string, string[]> ValidateDraft(ProductDraftRequest request, bool requireSlug)
    {
        var errors = new Dictionary<string, string[]>();
        static bool Slug(string? value) => value is { Length: >= 3 and <= 120 } &&
            Regex.IsMatch(value, "^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant);
        if ((requireSlug || request.Slug is not null) && !Slug(request.Slug)) errors["slug"] = ["Use a unique lowercase kebab-case slug (3-120 characters)."];
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160) errors["name"] = ["Name is required and limited to 160 characters."];
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 4000) errors["description"] = ["Description is required and limited to 4000 characters."];
        if (string.IsNullOrWhiteSpace(request.Category) || !Slug(request.Category)) errors["category"] = ["Category must be lowercase kebab-case."];
        if (string.IsNullOrWhiteSpace(request.Summary) || request.Summary.Trim().Length > 1000) errors["summary"] = ["Summary is required and limited to 1000 characters."];
        if (request.PriceMinorUnits is < 0 or > 1_000_000) errors["priceMinorUnits"] = ["Price must be between 0 and 1,000,000 minor units."];
        if (request.Currency is not { Length: 3 } || !request.Currency.All(char.IsAsciiLetter)) errors["currency"] = ["Currency must be a three-letter code."];
        return errors;
    }

    private static async Task<OwnerProductResponse> ToOwnerResponseAsync(ProductRecord product,
        PlatformDbContext db, CancellationToken token)
    {
        var listing = await db.CatalogueListings.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == product.Id, token);
        var releases = await db.ProductReleases.AsNoTracking().Where(x => x.ProductId == product.Id)
            .OrderByDescending(x => x.CreatedAtUtc).ToListAsync(token);
        var responseReleases = new List<OwnerReleaseResponse>(releases.Count);
        foreach (var release in releases)
        {
            var decisions = await (from decision in db.ProductReviewDecisions.AsNoTracking()
                join reviewer in db.Users.AsNoTracking() on decision.ReviewerUserId equals reviewer.Id
                where decision.ProductReleaseId == release.Id
                orderby decision.CreatedAtUtc descending
                select new OwnerDecisionResponse(decision.Action, decision.Comment, reviewer.DisplayName, decision.CreatedAtUtc))
                .ToListAsync(token);
            responseReleases.Add(new OwnerReleaseResponse(release.Id, release.Version, release.Status,
                release.ArtifactSha256, ReadUploadedFileName(release.ManifestJson, release.ArtifactRelativePath), release.CreatedAtUtc, decisions));
        }
        var status = releases.FirstOrDefault()?.Status ?? "draft";
        return new OwnerProductResponse(product.Id, product.Slug, product.Name, product.Description,
            listing?.Category ?? string.Empty, listing?.Summary ?? string.Empty, listing?.PriceMinorUnits ?? 0,
            listing?.Currency ?? "USD", status, responseReleases);
    }

    private static void AddAudit(PlatformDbContext db, PlatformUser actor, string action, string target, DateTimeOffset at) =>
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), TenantId = actor.TenantId, ActorUserId = actor.Id,
            Action = action, Target = target.Length > 160 ? target[..160] : target,
            Outcome = "succeeded", CreatedAtUtc = at
        });

    private static string ReadUploadedFileName(string manifestJson, string? artifactPath)
    {
        try
        {
            using var document = JsonDocument.Parse(manifestJson);
            if (document.RootElement.TryGetProperty("product", out var product) &&
                product.TryGetProperty("artifactFileName", out var fileName) &&
                fileName.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(fileName.GetString()))
                return fileName.GetString()!;
        }
        catch (JsonException) { }
        return Path.GetFileName(artifactPath ?? string.Empty);
    }
}
