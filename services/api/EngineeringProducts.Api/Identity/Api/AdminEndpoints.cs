using System.Security.Claims;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Approvals.Domain;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Identity.Api;

public sealed record AdminDashboardResponse(int Users, int Tenants, int PendingVendorApplications, int PendingProductListings, int PublishedProducts, int SuspendedUsers, string ApiStatus, string DatabaseStatus, DateTimeOffset GeneratedAtUtc);
public sealed record AdminUserResponse(Guid Id, Guid TenantId, string TenantName, string Email, string DisplayName, string TenantRole, bool IsVendor, bool IsVendorSuspended, bool IsSuspended, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);
public sealed record AdminUpdateUserRequest(string TenantRole, bool IsSuspended);
public sealed record AdminVendorResponse(Guid Id, Guid TenantId, string TenantName, Guid ApplicantUserId, string Email, string DisplayName, string BusinessName, string? Website, string Reason, string Status, bool IsVendorSuspended, DateTimeOffset CreatedAtUtc, DateTimeOffset? DecidedAtUtc, string? DecisionReason);
public sealed record AdminVendorDecisionRequest(string Decision, string Reason);
public sealed record AdminAuditResponse(Guid Id, Guid? TenantId, Guid? ActorUserId, string Action, string Target, string Outcome, DateTimeOffset CreatedAtUtc);
public sealed record AdminListingResponse(Guid ProductId, Guid ListingId, string Slug, string Name, string VendorName, string VendorSlug, string Category, string Summary, string Status, string[] Tags, string[] SupportedPlatforms, string[] Prerequisites, string[] Compatibility, string[] EvidenceUrls, string[] RequiredPermissions, string[] ThirdPartyDependencies, string[] Deliverables, string[] Exclusions, string SupportPolicy, string TestScope, string RequiredCosts, string RollbackSteps, string RiskClassification, bool SellerRightsConfirmed, bool ContentSafetyConfirmed, string PricingModel, decimal? PriceAmount, string Currency, string LicenseName, Guid? LatestReleaseId, string? LatestVersion, string? ArtifactSha256, long? ArtifactBytes, string? PackageValidationStatus, string[] PackageValidationEvidence, string SecurityScanStatus, bool IsPublished, DateTimeOffset UpdatedAtUtc);
public sealed record AdminListingDecisionRequest(string Decision, string Reason);
public sealed record AdminListingVisibilityRequest(bool IsPublished, string Reason);
public sealed record AdminReleaseRevocationRequest(string Reason);
public sealed record AdminMarketplaceReportDecisionRequest(string Decision, string Reason);
public sealed record AdminMarketplaceReportResponse(Guid Id, Guid ProductId, string Slug, string ListingName, string Category, string Details, string Status, string ReporterSubjectId, DateTimeOffset CreatedAtUtc, string? ResolutionNote, string? ResolvedBySubjectId, DateTimeOffset? ResolvedAtUtc);

public static class AdminEndpoints
{
    private static readonly string[] TenantRoles = ["tenant-admin", "product-publisher"];

    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin").RequireAuthorization("PlatformAdmin");
        group.MapGet("/me", CurrentAdminAsync);
        group.MapGet("/dashboard", DashboardAsync);
        group.MapGet("/users", ListUsersAsync);
        group.MapGet("/users/{userId:guid}", GetUserAsync);
        group.MapPut("/users/{userId:guid}", UpdateUserAsync);
        group.MapGet("/vendors", ListVendorsAsync);
        group.MapPost("/vendors/{requestId:guid}/decision", DecideVendorAsync);
        group.MapGet("/listings", ListListingsAsync);
        group.MapPost("/listings/{productId:guid}/decision", DecideListingAsync);
        group.MapPost("/listings/{productId:guid}/visibility", SetListingVisibilityAsync);
        group.MapPost("/releases/{releaseId:guid}/revoke", RevokeReleaseAsync);
        group.MapGet("/reports", ListMarketplaceReportsAsync);
        group.MapPost("/reports/{reportId:guid}/decision", DecideMarketplaceReportAsync);
        group.MapGet("/audit", ListAuditAsync);
        return endpoints;
    }

    public static bool HasAnyRole(ClaimsPrincipal principal, params string[] roles) =>
        principal.Claims.Any(claim =>
            (claim.Type == "role" || claim.Type == JwtSessionIssuer.TenantRoleClaim) &&
            roles.Contains(claim.Value, StringComparer.Ordinal));

    private static IResult CurrentAdminAsync(ClaimsPrincipal principal)
    {
        var roles = principal.Claims
            .Where(claim => claim.Type == "role" || claim.Type == JwtSessionIssuer.TenantRoleClaim)
            .Select(claim => claim.Value)
            .Where(role => role is "support-admin" or "product-moderator" or "finance-admin" or "platform-admin" or "super-admin")
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return roles.Length == 0 ? Results.Forbid() : Results.Ok(new { subjectId = principal.FindFirstValue("sub"), roles });
    }

    private static async Task<IResult> DashboardAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!HasAnyRole(principal, "support-admin", "product-moderator", "finance-admin", "platform-admin", "super-admin"))
            return Results.Forbid();

        var result = new AdminDashboardResponse(
            await db.Users.CountAsync(token),
            await db.Tenants.CountAsync(token),
            await db.Approvals.CountAsync(x => x.Action == "vendor.onboarding" && x.Status == "pending", token),
            await db.CatalogueListings.CountAsync(x => x.ListingType == "third-party" && x.SubmissionStatus == "pending", token),
            await db.Products.CountAsync(x => x.LifecycleStatus == "published", token),
            await db.Users.CountAsync(x => x.IsSuspended, token),
            "healthy",
            "connected",
            DateTimeOffset.UtcNow);
        return Results.Ok(result);
    }

    private static async Task<IResult> ListUsersAsync(ClaimsPrincipal principal, PlatformDbContext db, string? search, Guid? tenantId, int? limit, CancellationToken token)
    {
        if (!HasAnyRole(principal, "support-admin", "platform-admin", "super-admin"))
            return Results.Forbid();
        var query = db.Users.AsNoTracking().Join(db.Tenants.AsNoTracking(), user => user.TenantId, tenant => tenant.Id,
            (user, tenant) => new { user, tenant });
        if (tenantId.HasValue) query = query.Where(x => x.user.TenantId == tenantId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            if (term.Length > 120) return Results.BadRequest(new { error = "Search must be 120 characters or fewer." });
            query = query.Where(x => x.user.Email.Contains(term) || x.user.DisplayName.Contains(term) || x.tenant.Name.Contains(term));
        }
        var rows = await query.OrderBy(x => x.user.Email).Take(Math.Clamp(limit ?? 100, 1, 250))
            .Select(x => new AdminUserResponse(x.user.Id, x.user.TenantId, x.tenant.Name, x.user.Email,
                x.user.DisplayName, x.user.TenantRole, x.user.IsVendor, x.user.IsVendorSuspended, x.user.IsSuspended, x.user.CreatedAtUtc, x.user.UpdatedAtUtc))
            .ToListAsync(token);
        return Results.Ok(rows);
    }

    private static async Task<IResult> GetUserAsync(Guid userId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!HasAnyRole(principal, "support-admin", "platform-admin", "super-admin"))
            return Results.Forbid();
        var user = await db.Users.AsNoTracking().Where(x => x.Id == userId)
            .Join(db.Tenants.AsNoTracking(), x => x.TenantId, t => t.Id,
                (x, t) => new AdminUserResponse(x.Id, x.TenantId, t.Name, x.Email, x.DisplayName, x.TenantRole, x.IsVendor, x.IsVendorSuspended, x.IsSuspended, x.CreatedAtUtc, x.UpdatedAtUtc))
            .SingleOrDefaultAsync(token);
        return user is null ? Results.NotFound() : Results.Ok(user);
    }

    private static async Task<IResult> UpdateUserAsync(Guid userId, AdminUpdateUserRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!HasAnyRole(principal, "platform-admin", "super-admin"))
            return Results.Forbid();
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var actorId))
            return Results.Unauthorized();
        if (actorId == userId)
            return Results.Conflict(new { error = "Administrators cannot change their own role or suspension status." });
        var role = request.TenantRole?.Trim().ToLowerInvariant();
        if (role is null || !TenantRoles.Contains(role, StringComparer.Ordinal))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["tenantRole"] = ["Role must be tenant-admin or product-publisher. Vendor access is granted only by an approved vendor onboarding decision. Platform administrator roles are provisioned by the identity provider or operator bootstrap configuration."] });

        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, token);
        if (user is null) return Results.NotFound();
        user.TenantRole = role;
        user.IsSuspended = request.IsSuspended;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        var vendorProfile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == user.Id.ToString(), token);
        if (vendorProfile is not null)
        {
            vendorProfile.IsPublic = !user.IsSuspended && user.IsVendor && !user.IsVendorSuspended;
            vendorProfile.UpdatedAtUtc = user.UpdatedAtUtc;
            var vendorListings = await db.CatalogueListings.Where(x => x.VendorSubjectId == user.Id.ToString() && x.ListingType == "third-party" && x.SubmissionStatus == "approved").ToListAsync(token);
            foreach (var listing in vendorListings)
                listing.IsPublished = vendorProfile.IsPublic;
        }
        db.AuditEvents.Add(Audit(user.TenantId, actorId, "admin.user-updated", user.Id.ToString(), user.IsSuspended ? "suspended" : "succeeded", user.UpdatedAtUtc));
        await db.SaveChangesAsync(token);
        return await GetUserAsync(userId, principal, db, token);
    }

    private static async Task<IResult> ListVendorsAsync(ClaimsPrincipal principal, PlatformDbContext db, string? status, string? search, int? limit, CancellationToken token)
    {
        if (!HasAnyRole(principal, "support-admin", "product-moderator", "platform-admin", "super-admin"))
            return Results.Forbid();
        var query = db.Approvals.AsNoTracking().Where(x => x.Action == "vendor.onboarding");
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToLowerInvariant();
            if (normalized is not ("pending" or "approved" or "rejected" or "changes-requested"))
                return Results.BadRequest(new { error = "Unsupported vendor application status." });
            query = query.Where(x => x.Status == normalized);
        }
        var approvals = await query.OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(limit ?? 100, 1, 250)).ToListAsync(token);
        var ids = approvals.Select(x => Guid.TryParse(x.RequestedBySubjectId, out var id) ? id : Guid.Empty).Where(x => x != Guid.Empty).Distinct().ToArray();
        var users = await db.Users.AsNoTracking().Where(x => ids.Contains(x.Id)).Join(db.Tenants.AsNoTracking(), u => u.TenantId, t => t.Id,
            (u, t) => new { User = u, Tenant = t }).ToDictionaryAsync(x => x.User.Id, token);
        var rows = new List<AdminVendorResponse>();
        foreach (var approval in approvals)
        {
            if (!Guid.TryParse(approval.RequestedBySubjectId, out var applicantId) || !users.TryGetValue(applicantId, out var owner)) continue;
            VendorOnboardingDetails details;
            try { details = JsonSerializer.Deserialize<VendorOnboardingDetails>(approval.Reason) ?? new("Vendor application", null, "Details unavailable."); }
            catch (JsonException) { details = new("Vendor application", null, "Details unavailable."); }
            var row = new AdminVendorResponse(approval.Id, approval.TenantId, owner.Tenant.Name, applicantId,
                owner.User.Email, owner.User.DisplayName, details.BusinessName, details.Website, details.Reason,
                approval.Status, owner.User.IsVendorSuspended, approval.CreatedAtUtc, approval.DecidedAtUtc, approval.DecisionReason);
            if (string.IsNullOrWhiteSpace(search) || $"{row.BusinessName} {row.Email} {row.TenantName}".Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
                rows.Add(row);
        }
        return Results.Ok(rows);
    }

    private static async Task<IResult> DecideVendorAsync(Guid requestId, AdminVendorDecisionRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!HasAnyRole(principal, "product-moderator", "platform-admin", "super-admin"))
            return Results.Forbid();
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var actorId))
            return Results.Unauthorized();
        var decision = request.Decision?.Trim().ToLowerInvariant();
        var reason = request.Reason?.Trim();
        if (decision is not ("approved" or "rejected" or "changes-requested" or "suspended" or "reactivated") ||
            string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["decision"] = ["Choose approved, rejected, changes-requested, suspended or reactivated and provide a reason of at most 1000 characters."] });

        var approval = await db.Approvals.SingleOrDefaultAsync(x => x.Id == requestId && x.Action == "vendor.onboarding", token);
        if (approval is null) return Results.NotFound();
        if (decision is "suspended" or "reactivated")
        {
            if (approval.Status != "approved") return Results.Conflict(new { error = "Only an approved vendor can be suspended or reactivated." });
        }
        else if (approval.Status is not ("pending" or "changes-requested"))
        {
            return Results.Conflict(new { error = "This vendor application has already been decided." });
        }

        if (!Guid.TryParse(approval.RequestedBySubjectId, out var applicantId)) return Results.Conflict(new { error = "The applicant identity is invalid." });
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == applicantId && x.TenantId == approval.TenantId, token);
        if (user is null) return Results.Conflict(new { error = "The applicant account no longer exists." });

        var now = DateTimeOffset.UtcNow;
        if (decision == "approved")
        {
            if (user.IsSuspended) return Results.Conflict(new { error = "A suspended account cannot receive vendor access." });
            user.IsVendor = true;
            user.IsVendorSuspended = false;
            user.UpdatedAtUtc = now;
            var profile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == user.Id.ToString(), token);
            if (profile is null)
            {
                profile = new VendorProfile
                {
                    Id = Guid.NewGuid(), TenantId = user.TenantId, VendorSubjectId = user.Id.ToString(),
                    Slug = BuildVendorSlug(details.BusinessName, user.Id), BusinessName = details.BusinessName,
                    Website = details.Website, Description = "Approved publisher of engineering products.",
                    IsPublic = true, CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.VendorProfiles.Add(profile);
            }
            else
            {
                profile.BusinessName = details.BusinessName;
                profile.Website = details.Website;
                profile.IsPublic = true;
                profile.UpdatedAtUtc = now;
            }
            approval.Status = "approved";
        }
        else if (decision == "suspended")
        {
            if (!user.IsVendor || user.IsVendorSuspended) return Results.Conflict(new { error = "Vendor access is not currently active." });
            user.IsVendorSuspended = true;
            user.UpdatedAtUtc = now;
            var profile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == user.Id.ToString(), token);
            if (profile is not null) { profile.IsPublic = false; profile.UpdatedAtUtc = now; }
            var listings = await db.CatalogueListings.Where(x => x.VendorSubjectId == user.Id.ToString() && x.ListingType == "third-party").ToListAsync(token);
            foreach (var listing in listings) listing.IsPublished = false;
        }
        else if (decision == "reactivated")
        {
            if (!user.IsVendor || !user.IsVendorSuspended) return Results.Conflict(new { error = "Vendor access is not currently suspended." });
            if (user.IsSuspended) return Results.Conflict(new { error = "The account itself is suspended." });
            user.IsVendorSuspended = false;
            user.UpdatedAtUtc = now;
            var profile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == user.Id.ToString(), token);
            if (profile is not null) { profile.IsPublic = true; profile.UpdatedAtUtc = now; }
            var listings = await db.CatalogueListings.Where(x => x.VendorSubjectId == user.Id.ToString() && x.ListingType == "third-party" && x.SubmissionStatus == "approved").ToListAsync(token);
            foreach (var listing in listings)
                listing.IsPublished = profile is not null && await db.ProductReleases.AnyAsync(x => x.ProductId == listing.ProductId && x.Status == "published" && x.PublishedAtUtc != null, token);
        }
        else
        {
            approval.Status = decision;
        }
        approval.DecidedBySubjectId = actorId.ToString();
        approval.DecisionReason = reason;
        approval.DecidedAtUtc = now;
        db.Notifications.Add(new PlatformNotification
        {
            Id = Guid.NewGuid(), TenantId = approval.TenantId, RecipientSubjectId = approval.RequestedBySubjectId,
            Title = decision == "changes-requested" ? "Vendor application needs changes" : decision == "reactivated" ? "Vendor access reactivated" : $"Vendor application {decision}",
            Message = reason, CreatedAtUtc = now
        });
        db.AuditEvents.Add(Audit(approval.TenantId, actorId, $"admin.vendor-{decision}", approval.Id.ToString(), "succeeded", now));
        await db.SaveChangesAsync(token);
        return Results.Ok(new { approval.Id, approval.Status, approval.DecisionReason, approval.DecidedAtUtc, user.IsVendor, user.IsVendorSuspended, user.IsSuspended, user.TenantRole });
    }

    private static async Task<IResult> ListListingsAsync(ClaimsPrincipal principal, PlatformDbContext db, string? status, int? limit, CancellationToken token)
    {
        if (!HasAnyRole(principal, "product-moderator", "platform-admin", "super-admin"))
            return Results.Forbid();
        var query = from listing in db.CatalogueListings.AsNoTracking()
                    join product in db.Products.AsNoTracking() on listing.ProductId equals product.Id
                    join vendor in db.VendorProfiles.AsNoTracking() on listing.VendorSubjectId equals vendor.VendorSubjectId
                    where listing.ListingType == "third-party"
                    select new { listing, product, vendor };
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToLowerInvariant();
            if (normalized != "all")
            {
                if (normalized is not ("draft" or "pending" or "approved" or "rejected" or "changes-requested"))
                    return Results.BadRequest(new { error = "Unsupported listing review status." });
                query = query.Where(x => x.listing.SubmissionStatus == normalized);
            }
        }
        var rows = await query.OrderByDescending(x => x.listing.UpdatedAtUtc)
            .Take(Math.Clamp(limit ?? 100, 1, 250)).ToListAsync(token);
        var ids = rows.Select(x => x.product.Id).ToArray();
        var releaseRows = await db.ProductReleases.AsNoTracking()
            .Where(x => ids.Contains(x.ProductId) && x.Status == "published" && x.PublishedAtUtc != null)
            .OrderByDescending(x => x.PublishedAtUtc).ToListAsync(token);
        var latest = releaseRows.GroupBy(x => x.ProductId).ToDictionary(group => group.Key, group => group.First());
        var result = rows.Select(x => new AdminListingResponse(
            x.product.Id, x.listing.Id, x.product.Slug, x.product.Name, x.vendor.BusinessName, x.vendor.Slug,
            x.listing.Category, x.listing.Summary, x.listing.SubmissionStatus,
            ReadJsonList(x.listing.TagsJson), ReadJsonList(x.listing.SupportedPlatformsJson),
            ReadJsonList(x.listing.PrerequisitesJson), ReadJsonList(x.listing.CompatibilityJson), ReadJsonList(x.listing.EvidenceUrlsJson),
            ReadJsonList(x.listing.RequiredPermissionsJson), ReadJsonList(x.listing.ThirdPartyDependenciesJson),
            ReadJsonList(x.listing.DeliverablesJson), ReadJsonList(x.listing.ExclusionsJson),
            x.listing.SupportPolicy, x.listing.TestScope, x.listing.RequiredCosts, x.listing.RollbackSteps, x.listing.RiskClassification,
            x.listing.SellerRightsConfirmed, x.listing.ContentSafetyConfirmed,
            x.listing.PricingModel, x.listing.PriceAmount, x.listing.Currency, x.listing.LicenseName,
            latest.GetValueOrDefault(x.product.Id)?.Id, latest.GetValueOrDefault(x.product.Id)?.Version, latest.GetValueOrDefault(x.product.Id)?.ArtifactSha256,
            latest.GetValueOrDefault(x.product.Id)?.ArtifactBytes, latest.GetValueOrDefault(x.product.Id)?.Status,
            latest.TryGetValue(x.product.Id, out var release) ? ReadJsonList(release.ValidationEvidenceJson) : [],
            "not-run", x.listing.IsPublished, x.listing.UpdatedAtUtc)).ToArray();
        return Results.Ok(result);
    }

    private static async Task<IResult> DecideListingAsync(Guid productId, AdminListingDecisionRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!HasAnyRole(principal, "product-moderator", "platform-admin", "super-admin"))
            return Results.Forbid();
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var actorId))
            return Results.Unauthorized();
        var decision = request.Decision?.Trim().ToLowerInvariant();
        var reason = request.Reason?.Trim();
        if (decision is not ("approved" or "rejected" or "changes-requested") ||
            string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["decision"] = ["Choose approved, rejected or changes-requested and provide a reason of at most 1000 characters."] });

        var row = await db.CatalogueListings.Join(db.Products, listing => listing.ProductId, product => product.Id,
            (listing, product) => new { listing, product })
            .SingleOrDefaultAsync(x => x.product.Id == productId && x.listing.ListingType == "third-party", token);
        if (row is null) return Results.NotFound();
        if (row.listing.SubmissionStatus != "pending")
            return Results.Conflict(new { error = "Only a pending third-party listing can be moderated." });
        var profile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == row.listing.VendorSubjectId, token);
        if (profile is null || !Guid.TryParse(row.listing.VendorSubjectId, out var vendorId))
            return Results.Conflict(new { error = "The vendor profile or account no longer exists." });
        var vendor = await db.Users.SingleOrDefaultAsync(x => x.Id == vendorId, token);
        if (vendor is null) return Results.Conflict(new { error = "The vendor profile or account no longer exists." });
        if (decision == "approved")
        {
            if (row.listing.PricingModel != "free" || row.listing.PriceAmount is > 0)
                return Results.Conflict(new { error = "Paid listings cannot be approved in the free-only MVP." });
            if (!row.listing.SellerRightsConfirmed || !row.listing.ContentSafetyConfirmed ||
                string.IsNullOrWhiteSpace(row.listing.SupportPolicy) || string.IsNullOrWhiteSpace(row.listing.TestScope) ||
                string.IsNullOrWhiteSpace(row.listing.RequiredCosts) || string.IsNullOrWhiteSpace(row.listing.RollbackSteps) ||
                string.IsNullOrWhiteSpace(row.listing.RiskClassification))
                return Results.Conflict(new { error = "The seller has not completed the required rights, safety and operating disclosures." });
            if (!vendor.IsVendor || vendor.IsVendorSuspended || vendor.IsSuspended || !profile.IsPublic)
                return Results.Conflict(new { error = "Vendor access must be active before a listing can be approved." });
            if (row.product.LifecycleStatus != "published" ||
                !await db.ProductReleases.AnyAsync(x => x.ProductId == productId && x.Status == "published" && x.PublishedAtUtc != null, token))
                return Results.Conflict(new { error = "A published product release is required before catalogue approval." });
        }

        var approval = await db.Approvals.Where(x => x.Action == "catalogue.listing" && x.Resource == productId.ToString() && x.Status == "pending")
            .OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(token);
        if (approval is null) return Results.Conflict(new { error = "The moderation request is missing or already decided." });
        var now = DateTimeOffset.UtcNow;
        row.listing.SubmissionStatus = decision!;
        row.listing.IsPublished = decision == "approved";
        row.listing.UpdatedAtUtc = now;
        approval.Status = decision!;
        approval.DecidedBySubjectId = actorId.ToString();
        approval.DecisionReason = reason;
        approval.DecidedAtUtc = now;
        db.Notifications.Add(new PlatformNotification
        {
            Id = Guid.NewGuid(), TenantId = profile.TenantId, RecipientSubjectId = vendor.Id.ToString(),
            Title = decision == "changes-requested" ? "Product listing needs changes" : "Product listing " + decision,
            Message = reason, CreatedAtUtc = now
        });
        db.AuditEvents.Add(Audit(profile.TenantId, actorId, "admin.listing-" + decision, productId.ToString(), "succeeded", now));
        await db.SaveChangesAsync(token);
        return Results.Ok(new { productId, row.listing.SubmissionStatus, row.listing.IsPublished, approval.DecisionReason, approval.DecidedAtUtc });
    }

    private static async Task<IResult> SetListingVisibilityAsync(Guid productId, AdminListingVisibilityRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!HasAnyRole(principal, "product-moderator", "platform-admin", "super-admin"))
            return Results.Forbid();
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var actorId))
            return Results.Unauthorized();
        var reason = request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = ["A reason of at most 1000 characters is required."] });

        var row = await db.CatalogueListings.Join(db.Products, listing => listing.ProductId, product => product.Id,
            (listing, product) => new { listing, product })
            .SingleOrDefaultAsync(x => x.product.Id == productId && x.listing.ListingType == "third-party", token);
        if (row is null) return Results.NotFound();
        if (row.listing.SubmissionStatus != "approved")
            return Results.Conflict(new { error = "Only an approved listing can be disabled or restored." });

        if (!Guid.TryParse(row.listing.VendorSubjectId, out var vendorId))
            return Results.Conflict(new { error = "The listing vendor reference is invalid." });
        var vendorAccount = await db.Users.SingleOrDefaultAsync(x => x.Id == vendorId, token);
        if (vendorAccount is null)
            return Results.Conflict(new { error = "The listing vendor account no longer exists." });

        if (request.IsPublished)
        {
            if (row.product.LifecycleStatus != "published")
                return Results.Conflict(new { error = "The product is not in a published lifecycle state." });
            if (!await db.ProductReleases.AnyAsync(x => x.ProductId == productId && x.Status == "published" && x.PublishedAtUtc != null, token))
                return Results.Conflict(new { error = "A published technical release is required before restoring catalogue visibility." });
            var profile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == row.listing.VendorSubjectId, token);
            if (vendorAccount.IsSuspended || !vendorAccount.IsVendor || vendorAccount.IsVendorSuspended || profile is null || !profile.IsPublic)
                return Results.Conflict(new { error = "The vendor account and public profile must be active before restoring visibility." });
        }

        if (row.listing.IsPublished == request.IsPublished)
            return Results.Ok(new { productId, row.listing.IsPublished, changed = false });

        var now = DateTimeOffset.UtcNow;
        row.listing.IsPublished = request.IsPublished;
        row.listing.UpdatedAtUtc = now;
        db.AuditEvents.Add(Audit(vendorAccount.TenantId, actorId, request.IsPublished ? "admin.listing-restored" : "admin.listing-disabled",
            productId.ToString(), "succeeded", now));
        await db.SaveChangesAsync(token);
        return Results.Ok(new { productId, row.listing.IsPublished, changed = true });
    }

    private static async Task<IResult> RevokeReleaseAsync(Guid releaseId, AdminReleaseRevocationRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!HasAnyRole(principal, "product-moderator", "platform-admin", "super-admin"))
            return Results.Forbid();
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var actorId))
            return Results.Unauthorized();

        var reason = request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 120)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = ["A reason of at most 120 characters is required."] });

        var release = await db.ProductReleases.SingleOrDefaultAsync(x => x.Id == releaseId, token);
        if (release is null)
            return Results.NotFound();
        if (release.Status != "published" || release.PublishedAtUtc is null)
            return Results.Conflict(new { error = "Only a currently published release can be revoked." });

        var now = DateTimeOffset.UtcNow;
        release.Status = "revoked";

        var hasAnotherPublishedRelease = await db.ProductReleases.AnyAsync(
            x => x.ProductId == release.ProductId && x.Id != releaseId && x.Status == "published" && x.PublishedAtUtc != null,
            token);
        var listing = await db.CatalogueListings.SingleOrDefaultAsync(x => x.ProductId == release.ProductId, token);
        if (listing is not null && !hasAnotherPublishedRelease)
        {
            listing.IsPublished = false;
            listing.UpdatedAtUtc = now;
        }

        Guid? tenantId = null;
        if (listing?.VendorSubjectId is { Length: > 0 } vendorSubjectId && Guid.TryParse(vendorSubjectId, out var vendorId))
            tenantId = await db.Users.AsNoTracking().Where(x => x.Id == vendorId).Select(x => (Guid?)x.TenantId).SingleOrDefaultAsync(token);

        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ActorUserId = actorId,
            Action = "admin.release-revoked",
            Target = releaseId.ToString("N") + ":" + reason,
            Outcome = "succeeded",
            CreatedAtUtc = now
        });

        await db.SaveChangesAsync(token);
        return Results.Ok(new { releaseId, status = release.Status, listingHidden = listing is not null && !hasAnotherPublishedRelease });
    }

    private static async Task<IResult> ListMarketplaceReportsAsync(ClaimsPrincipal principal, PlatformDbContext db, string? status, int? limit, CancellationToken token)
    {
        if (!HasAnyRole(principal, "product-moderator", "support-admin", "platform-admin", "super-admin")) return Results.Forbid();
        var query = db.MarketplaceListingReports.AsNoTracking().Join(db.Products.AsNoTracking(),
            report => report.ProductId, product => product.Id, (report, product) => new { report, product });
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToLowerInvariant();
            if (normalized is not ("pending" or "resolved" or "dismissed")) return Results.BadRequest(new { error = "Status must be pending, resolved or dismissed." });
            query = query.Where(x => x.report.Status == normalized);
        }
        var rows = await query.OrderBy(x => x.report.Status == "pending" ? 0 : 1).ThenByDescending(x => x.report.CreatedAtUtc)
            .Take(Math.Clamp(limit ?? 100, 1, 250))
            .Select(x => new AdminMarketplaceReportResponse(x.report.Id, x.product.Id, x.product.Slug, x.product.Name,
                x.report.Category, x.report.Details, x.report.Status, x.report.ReporterSubjectId, x.report.CreatedAtUtc,
                x.report.ResolutionNote, x.report.ResolvedBySubjectId, x.report.ResolvedAtUtc)).ToListAsync(token);
        return Results.Ok(rows);
    }

    private static async Task<IResult> DecideMarketplaceReportAsync(Guid reportId, AdminMarketplaceReportDecisionRequest request,
        ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!HasAnyRole(principal, "product-moderator", "platform-admin", "super-admin")) return Results.Forbid();
        var subject = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject)) return Results.Unauthorized();
        var decision = request.Decision?.Trim().ToLowerInvariant();
        var reason = request.Reason?.Trim();
        if (decision is not ("resolved" or "dismissed" or "suspend-listing") || string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["decision"] = ["Choose resolved, dismissed or suspend-listing and provide a reason of at most 1000 characters."] });
        var report = await db.MarketplaceListingReports.SingleOrDefaultAsync(x => x.Id == reportId, token);
        if (report is null) return Results.NotFound();
        if (report.Status != "pending") return Results.Conflict(new { error = "Only pending reports can be decided." });
        var listing = await db.CatalogueListings.SingleOrDefaultAsync(x => x.ProductId == report.ProductId, token);
        if (decision == "suspend-listing")
        {
            if (listing is null || !listing.IsPublished) return Results.Conflict(new { error = "The listing is already unavailable." });
            listing.IsPublished = false;
            listing.UpdatedAtUtc = DateTimeOffset.UtcNow;
            if (!string.IsNullOrWhiteSpace(listing.VendorSubjectId))
            {
                var vendorProfile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == listing.VendorSubjectId, token);
                if (vendorProfile is not null && Guid.TryParse(listing.VendorSubjectId, out var vendorId))
                    db.Notifications.Add(new PlatformNotification
                    {
                        Id = Guid.NewGuid(), TenantId = vendorProfile.TenantId, RecipientSubjectId = vendorId.ToString(),
                        Title = "Marketplace listing temporarily suspended", Message = reason, CreatedAtUtc = listing.UpdatedAtUtc
                    });
            }
        }
        var now = DateTimeOffset.UtcNow;
        report.Status = decision == "dismissed" ? "dismissed" : "resolved";
        report.ResolutionNote = reason;
        report.ResolvedBySubjectId = subject;
        report.ResolvedAtUtc = now;
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), ActorUserId = Guid.TryParse(subject, out var actorId) ? actorId : null,
            Action = decision == "suspend-listing" ? "admin.report-listing-suspended" : "admin.listing-report-" + report.Status,
            Target = report.ProductId.ToString("N") + ":" + report.Id.ToString("N"), Outcome = "succeeded", CreatedAtUtc = now
        });
        await db.SaveChangesAsync(token);
        return Results.Ok(new { report.Id, report.Status, report.ResolutionNote, report.ResolvedAtUtc, listingHidden = decision == "suspend-listing" });
    }

    private static string[] ReadJsonList(string json)
    {
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    private static async Task<IResult> ListAuditAsync(ClaimsPrincipal principal, PlatformDbContext db, int? limit, CancellationToken token)
    {
        if (!HasAnyRole(principal, "support-admin", "platform-admin", "super-admin"))
            return Results.Forbid();
        var rows = await db.AuditEvents.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(Math.Clamp(limit ?? 100, 1, 250))
            .Select(x => new AdminAuditResponse(x.Id, x.TenantId, x.ActorUserId, x.Action, x.Target, x.Outcome, x.CreatedAtUtc))
            .ToListAsync(token);
        return Results.Ok(rows);
    }

    private static string BuildVendorSlug(string businessName, Guid userId)
    {
        var normalized = new string(businessName.ToLowerInvariant()
            .Select(character => char.IsAsciiLetterOrDigit(character) ? character : '-')
            .ToArray());
        while (normalized.Contains("--", StringComparison.Ordinal))
            normalized = normalized.Replace("--", "-", StringComparison.Ordinal);
        normalized = normalized.Trim('-');
        if (normalized.Length > 100) normalized = normalized[..100].TrimEnd('-');
        if (string.IsNullOrWhiteSpace(normalized)) normalized = "vendor";
        return normalized + "-" + userId.ToString("N")[..8];
    }

    private static PlatformAuditEvent Audit(Guid tenantId, Guid actorId, string action, string target, string outcome, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = actorId, Action = action,
        Target = target.Length > 160 ? target[..160] : target, Outcome = outcome, CreatedAtUtc = now
    };
}
