using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Commerce.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Products.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;

namespace EngineeringProducts.Api.Commerce.Api;

public sealed record DevelopmentPurchaseResponse(
    Guid PurchaseId,
    Guid EntitlementId,
    string ProductSlug,
    string Version,
    int PriceMinorUnits,
    string Currency,
    string PaymentStatus,
    bool IsSimulation,
    string Notice,
    DateTimeOffset CreatedAtUtc);

public sealed record PurchaseHistoryItem(
    Guid PurchaseId,
    string ProductSlug,
    string ProductName,
    string Version,
    int PriceMinorUnits,
    string Currency,
    string PaymentStatus,
    DateTimeOffset CreatedAtUtc,
    bool HasActiveEntitlement,
    DateTimeOffset? ExpiresAtUtc);

public static class CommerceEndpoints
{
    public static IEndpointRouteBuilder MapCommerceEndpoints(this IEndpointRouteBuilder endpoints, IHostEnvironment environment, bool sandboxEnabled = false, bool hostedPreview = false)
    {
        var group = endpoints.MapGroup("/api/commerce");

        if (!environment.IsDevelopment() && !sandboxEnabled && !hostedPreview)
        {
            group.MapPost("/purchases/{slug}", () => Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Checkout is unavailable outside Development; no payment provider is configured."))
                .AllowAnonymous();
            group.MapGet("/purchases", () => Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Customer purchase history is unavailable."))
                .AllowAnonymous();
            group.MapGet("/downloads/{slug}", () => Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Customer downloads are unavailable outside Development."))
                .AllowAnonymous();
            return endpoints;
        }

        if (!sandboxEnabled) group.MapPost("/purchases/{slug}", PurchaseAsync)
            .RequireAuthorization()
            .WithName("CreateDevelopmentSimulatedPurchase");
        group.MapGet("/purchases", GetPurchasesAsync)
            .RequireAuthorization()
            .WithName("GetCurrentUserPurchases");
        group.MapGet("/purchases/{id:guid}", GetPurchaseAsync)
            .RequireAuthorization()
            .WithName("GetCurrentUserPurchase");
        group.MapGet("/downloads/{slug}", DownloadAsync)
            .RequireAuthorization()
            .RequireRateLimiting("marketplace-download")
            .WithName("DownloadEntitledProductRelease");

        return endpoints;
    }

    private static async Task<IResult> PurchaseAsync(
        string slug,
        ClaimsPrincipal principal,
        PlatformDbContext db,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(principal, out var userId, out var tenantId)) return Results.Unauthorized();

        var user = await db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.TenantId == tenantId)
            .Select(x => new { x.Id, x.TenantId })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null) return Results.Unauthorized();

        var listing = await (
            from product in db.Products.AsNoTracking()
            join catalogue in db.CatalogueListings.AsNoTracking() on product.Id equals catalogue.ProductId
            join release in db.ProductReleases.AsNoTracking() on product.Id equals release.ProductId
            where product.Slug == slug && catalogue.IsPublished && release.Status == "published" && release.PublishedAtUtc != null
            orderby release.PublishedAtUtc descending
            select new { Product = product, Catalogue = catalogue, Release = release }
        ).FirstOrDefaultAsync(cancellationToken);
        if (listing is null) return Results.NotFound();

        if (await db.CommerceEntitlements.AnyAsync(x => x.TenantId == tenantId && x.UserId == userId &&
                x.ProductReleaseId == listing.Release.Id && x.RevokedAtUtc == null &&
                (x.ExpiresAtUtc == null || x.ExpiresAtUtc > DateTimeOffset.UtcNow), cancellationToken))
            return Results.Conflict(new { error = "An active entitlement already exists for this release." });

        var artifact = ProductArtifactStorage.Resolve(configuration, environment, listing.Release.ArtifactRelativePath);
        if (artifact is null || !await ProductArtifactStorage.VerifySha256Async(artifact, listing.Release.ArtifactSha256, cancellationToken))
            return Results.Conflict(new { error = "This release does not have a verified downloadable package." });

        var now = DateTimeOffset.UtcNow;
        var purchase = new CommercePurchase
        {
            Id = Guid.NewGuid(), TenantId = tenantId, UserId = userId, ProductId = listing.Product.Id,
            ProductReleaseId = listing.Release.Id, PriceMinorUnits = listing.Catalogue.PriceMinorUnits,
            Currency = listing.Catalogue.Currency, PaymentStatus = "simulation-only", CreatedAtUtc = now
        };
        var entitlement = new CommerceEntitlement
        {
            Id = Guid.NewGuid(), TenantId = tenantId, UserId = userId,
            ProductReleaseId = listing.Release.Id, PurchaseId = purchase.Id, GrantedAtUtc = now
        };
        db.CommercePurchases.Add(purchase);
        db.CommerceEntitlements.Add(entitlement);
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = userId,
            Action = "commerce.development-purchase-simulated", Target = listing.Product.Slug,
            Outcome = "succeeded", CreatedAtUtc = now
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            SchemaName: "commerce",
            TableName: "entitlements",
            ConstraintName: "IX_entitlements_TenantId_UserId_ProductReleaseId"
        })
        {
            return Results.Conflict(new { error = "An entitlement already exists for this release." });
        }

        return Results.Created($"/api/commerce/purchases/{purchase.Id}", new DevelopmentPurchaseResponse(
            purchase.Id, entitlement.Id, listing.Product.Slug, listing.Release.Version,
            purchase.PriceMinorUnits, purchase.Currency, purchase.PaymentStatus, true,
            "Development simulation only. No payment method was used and no money was collected.", now));
    }

    private static async Task<IResult> GetPurchasesAsync(
        ClaimsPrincipal principal,
        PlatformDbContext db,
        IConfiguration configuration, IWebHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(principal, out var userId, out var tenantId)) return Results.Unauthorized();

        var sandbox = SandboxCommerceEndpoints.Enabled(environment, configuration);
        var now = DateTimeOffset.UtcNow;
        var items = await (
            from purchase in db.CommercePurchases.AsNoTracking()
            join product in db.Products.AsNoTracking() on purchase.ProductId equals product.Id
            join release in db.ProductReleases.AsNoTracking() on purchase.ProductReleaseId equals release.Id
            join entitlement in db.CommerceEntitlements.AsNoTracking() on purchase.Id equals entitlement.PurchaseId into entitlements
            from entitlement in entitlements.DefaultIfEmpty()
            where purchase.TenantId == tenantId && purchase.UserId == userId
                && (!sandbox || purchase.PaymentStatus.StartsWith("sandbox-"))
            orderby purchase.CreatedAtUtc descending
            select new PurchaseHistoryItem(
                purchase.Id, product.Slug, product.Name, release.Version, purchase.PriceMinorUnits,
                purchase.Currency, purchase.PaymentStatus, purchase.CreatedAtUtc,
                (!sandbox || purchase.PaymentStatus == "sandbox-completed") &&
                    entitlement != null && entitlement.RevokedAtUtc == null &&
                    (entitlement.ExpiresAtUtc == null || entitlement.ExpiresAtUtc > now),
                entitlement == null ? null : entitlement.ExpiresAtUtc)
        ).Take(50).ToListAsync(cancellationToken);

        return Results.Ok(items);
    }

    private static async Task<IResult> GetPurchaseAsync(
        Guid id,
        ClaimsPrincipal principal,
        PlatformDbContext db,
        IConfiguration configuration, IWebHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(principal, out var userId, out var tenantId)) return Results.Unauthorized();
        var sandbox = SandboxCommerceEndpoints.Enabled(environment, configuration);
        var now = DateTimeOffset.UtcNow;
        var item = await (
            from purchase in db.CommercePurchases.AsNoTracking()
            join product in db.Products.AsNoTracking() on purchase.ProductId equals product.Id
            join release in db.ProductReleases.AsNoTracking() on purchase.ProductReleaseId equals release.Id
            join entitlement in db.CommerceEntitlements.AsNoTracking() on purchase.Id equals entitlement.PurchaseId into entitlements
            from entitlement in entitlements.DefaultIfEmpty()
            where purchase.Id == id && purchase.TenantId == tenantId && purchase.UserId == userId
                && (!sandbox || purchase.PaymentStatus.StartsWith("sandbox-"))
            select new PurchaseHistoryItem(
                purchase.Id, product.Slug, product.Name, release.Version, purchase.PriceMinorUnits,
                purchase.Currency, purchase.PaymentStatus, purchase.CreatedAtUtc,
                (!sandbox || purchase.PaymentStatus == "sandbox-completed") &&
                    entitlement != null && entitlement.RevokedAtUtc == null &&
                    (entitlement.ExpiresAtUtc == null || entitlement.ExpiresAtUtc > now),
                entitlement == null ? null : entitlement.ExpiresAtUtc)
        ).SingleOrDefaultAsync(cancellationToken);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    private static async Task<IResult> DownloadAsync(
        string slug,
        ClaimsPrincipal principal,
        PlatformDbContext db,
        IConfiguration configuration,
        IWebHostEnvironment environment,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(principal, out var userId, out var tenantId)) return Results.Unauthorized();

        var sandbox = SandboxCommerceEndpoints.Enabled(environment, configuration);
        var eligible = await (
            from entitlement in db.CommerceEntitlements.AsNoTracking()
            join purchase in db.CommercePurchases.AsNoTracking() on entitlement.PurchaseId equals purchase.Id
            join release in db.ProductReleases.AsNoTracking() on entitlement.ProductReleaseId equals release.Id
            join product in db.Products.AsNoTracking() on release.ProductId equals product.Id
            where entitlement.TenantId == tenantId && entitlement.UserId == userId && product.Slug == slug &&
                (!sandbox || purchase.PaymentStatus == "sandbox-completed") &&
                release.Status == "published" && release.PublishedAtUtc != null && entitlement.RevokedAtUtc == null &&
                (entitlement.ExpiresAtUtc == null || entitlement.ExpiresAtUtc > DateTimeOffset.UtcNow)
            orderby release.PublishedAtUtc descending
            select new { Product = product, Release = release }
        ).FirstOrDefaultAsync(cancellationToken);
        if (eligible is null)
        {
            db.AuditEvents.Add(new PlatformAuditEvent
            {
                Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = userId,
                Action = "commerce.product-download-denied", Target = slug.Length > 160 ? slug[..160] : slug,
                Outcome = "denied", CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            return Results.NotFound();
        }

        var artifact = ProductArtifactStorage.Resolve(configuration, environment, eligible.Release.ArtifactRelativePath);
        var isAzureBlob = artifact is not null && AzureBlobArtifactStorage.IsLocation(artifact);
        var verifiedBlob = isAzureBlob
            ? await AzureBlobArtifactStorage.OpenVerifiedReadAsync(artifact!, eligible.Release.ArtifactSha256, cancellationToken)
            : null;
        var verified = isAzureBlob ? verifiedBlob is not null
            : artifact is not null && await ProductArtifactStorage.VerifySha256Async(
                artifact, eligible.Release.ArtifactSha256, cancellationToken);
        if (!verified)
        {
            db.AuditEvents.Add(new PlatformAuditEvent
            {
                Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = userId,
                Action = "commerce.product-download-integrity-failed", Target = eligible.Product.Slug,
                Outcome = "denied", CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The verified package is unavailable.");
        }

        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = userId,
            Action = "commerce.product-download", Target = eligible.Product.Slug,
            Outcome = "succeeded", CreatedAtUtc = DateTimeOffset.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            if (verifiedBlob is not null) await verifiedBlob.DisposeAsync();
            throw;
        }

        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.Pragma = "no-cache";
        if (verifiedBlob is not null)
            return Results.Stream(verifiedBlob, "application/zip", Path.GetFileName(artifact!),
                enableRangeProcessing: false);
        var signedUrl = ProductArtifactStorage.CreateAuthorizedDownloadUrl(configuration, environment,
            eligible.Release.ArtifactRelativePath, TimeSpan.FromMinutes(2));
        if (signedUrl is not null) return Results.Redirect(signedUrl, permanent: false, preserveMethod: false);
        var fileName = Path.GetFileName(artifact!);
        var stream = await ProductArtifactStorage.OpenReadAsync(configuration, environment,
            eligible.Release.ArtifactRelativePath, cancellationToken);
        return stream is null
            ? Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The verified package is unavailable.")
            : Results.Stream(stream, "application/octet-stream", fileName, enableRangeProcessing: false);
    }

    private static bool TryGetIdentity(ClaimsPrincipal principal, out Guid userId, out Guid tenantId)
    {
        var hasUser = Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
        var hasTenant = Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId);
        return hasUser && hasTenant;
    }

}
