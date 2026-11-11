using System.Security.Claims;
using System.Text.Json;
using EngineeringProducts.Api.Approvals.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Products.Api;
using EngineeringProducts.Api.Products.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Catalogue.Api;

public sealed record VendorListingWriteRequest(
    string Slug, string Name, string Description, string Category, string Summary,
    string[] Tags, string[] Screenshots, string[] DocumentationUrls, string[] SupportedPlatforms,
    string[] Dependencies, string[] Prerequisites, string[] Compatibility, string[] EvidenceUrls,
    string[] RequiredPermissions, string[] ThirdPartyDependencies, string[] Deliverables, string[] Exclusions,
    string SupportPolicy, string TestScope, string RequiredCosts, string RollbackSteps, string RiskClassification,
    bool SellerRightsConfirmed, bool ContentSafetyConfirmed,
    string PricingModel, decimal? PriceAmount, string Currency, string LicenseName, string? LicenseTermsUrl, string ReleaseNotes);
public sealed record VendorListingResponse(
    Guid ProductId, Guid ListingId, string Slug, string Name, string Description, string Category, string Summary,
    string ListingType, string SubmissionStatus, bool IsPublished, string[] Tags, string[] Screenshots,
    string[] DocumentationUrls, string[] SupportedPlatforms, string[] Dependencies, string PricingModel,
    decimal? PriceAmount, string Currency, string LicenseName, string? LicenseTermsUrl, string ReleaseNotes,
    string[] Prerequisites, string[] Compatibility, string[] EvidenceUrls, string[] RequiredPermissions,
    string[] ThirdPartyDependencies, string[] Deliverables, string[] Exclusions,
    string SupportPolicy, string TestScope, string RequiredCosts, string RollbackSteps, string RiskClassification,
    bool SellerRightsConfirmed, bool ContentSafetyConfirmed,
    string ProductLifecycleStatus, string? LatestPublishedVersion, DateTimeOffset UpdatedAtUtc);
public sealed record VendorProfileWriteRequest(string BusinessName, string? Website, string Description);
public sealed record PublicVendorProfileResponse(string Slug, string BusinessName, string? Website, string Description, IReadOnlyList<VendorListingResponse> Products);

public static class VendorCatalogueEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] PricingModels = ["free"];

    public static IEndpointRouteBuilder MapVendorCatalogueEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var vendor = endpoints.MapGroup("/api/vendor").RequireAuthorization(ProductAuthorizationPolicies.Vendor);
        vendor.MapGet("/profile", GetOwnProfileAsync);
        vendor.MapPut("/profile", UpdateOwnProfileAsync);
        vendor.MapGet("/listings", ListOwnListingsAsync);
        vendor.MapPost("/listings", CreateListingAsync);
        vendor.MapPut("/listings/{productId:guid}", UpdateListingAsync);
        vendor.MapPost("/listings/{productId:guid}/submit", SubmitListingAsync);

        endpoints.MapGet("/api/catalogue/vendors/{slug}", GetPublicVendorAsync)
            .WithName("GetPublicVendorProfile");
        return endpoints;
    }

    private static async Task<IResult> GetOwnProfileAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        var subject = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject)) return Results.Unauthorized();
        var profile = await db.VendorProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.VendorSubjectId == subject, token);
        return profile is null ? Results.NotFound() : Results.Ok(profile);
    }

    private static async Task<IResult> UpdateOwnProfileAsync(VendorProfileWriteRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        var subject = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject)) return Results.Unauthorized();
        var errors = ValidateProfile(request);
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var profile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == subject, token);
        if (profile is null || !profile.IsPublic) return Results.NotFound();
        profile.BusinessName = request.BusinessName.Trim();
        profile.Website = NormalizeUrl(request.Website);
        profile.Description = request.Description.Trim();
        profile.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit(profile.TenantId, subject, "vendor.profile-updated", profile.Id.ToString(), profile.UpdatedAtUtc));
        await db.SaveChangesAsync(token);
        return Results.Ok(profile);
    }

    private static async Task<IResult> ListOwnListingsAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        var subject = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject)) return Results.Unauthorized();
        var rows = await db.CatalogueListings.AsNoTracking()
            .Where(x => x.ListingType == "third-party" && x.VendorSubjectId == subject)
            .Join(db.Products.AsNoTracking(), listing => listing.ProductId, product => product.Id, (listing, product) => new { listing, product })
            .OrderByDescending(x => x.listing.UpdatedAtUtc)
            .ToListAsync(token);
        var productIds = rows.Select(x => x.product.Id).ToArray();
        var latest = await db.ProductReleases.AsNoTracking()
            .Where(x => productIds.Contains(x.ProductId) && x.Status == "published" && x.PublishedAtUtc != null)
            .GroupBy(x => x.ProductId)
            .Select(group => new { ProductId = group.Key, Version = group.OrderByDescending(x => x.PublishedAtUtc).Select(x => x.Version).First() })
            .ToDictionaryAsync(x => x.ProductId, x => x.Version, token);
        return Results.Ok(rows.Select(x => ToResponse(x.listing, x.product, latest.GetValueOrDefault(x.product.Id))).ToArray());
    }

    private static async Task<IResult> CreateListingAsync(VendorListingWriteRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        var subject = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject)) return Results.Unauthorized();
        var profile = await db.VendorProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.VendorSubjectId == subject && x.IsPublic, token);
        if (profile is null) return Results.Forbid();
        var errors = ValidateListing(request);
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        if (await db.Products.AnyAsync(x => x.Slug == request.Slug, token))
            return Results.Conflict(new { error = "This slug already belongs to a Product Registry identity. Use the existing product instead of creating a duplicate." });

        var now = DateTimeOffset.UtcNow;
        var product = new ProductRecord
        {
            Id = Guid.NewGuid(), Slug = request.Slug, Name = request.Name.Trim(),
            Description = request.Description.Trim(), OwnerSubjectId = subject,
            LifecycleStatus = "draft", CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var listing = new CatalogueListing
        {
            Id = Guid.NewGuid(), ProductId = product.Id, Category = request.Category.Trim(),
            Summary = request.Summary.Trim(), IsPublished = false, SortOrder = 0,
            ListingType = "third-party", SubmissionStatus = "draft", VendorSubjectId = subject,
            TagsJson = JsonSerializer.Serialize(NormalizeList(request.Tags), JsonOptions),
            ScreenshotsJson = JsonSerializer.Serialize(NormalizeList(request.Screenshots), JsonOptions),
            DocumentationUrlsJson = JsonSerializer.Serialize(NormalizeList(request.DocumentationUrls), JsonOptions),
            SupportedPlatformsJson = JsonSerializer.Serialize(NormalizeList(request.SupportedPlatforms), JsonOptions),
            DependenciesJson = JsonSerializer.Serialize(NormalizeList(request.Dependencies), JsonOptions),
            PrerequisitesJson = JsonSerializer.Serialize(NormalizeList(request.Prerequisites), JsonOptions),
            CompatibilityJson = JsonSerializer.Serialize(NormalizeList(request.Compatibility), JsonOptions),
            EvidenceUrlsJson = JsonSerializer.Serialize(NormalizeList(request.EvidenceUrls), JsonOptions),
            RequiredPermissionsJson = JsonSerializer.Serialize(NormalizeList(request.RequiredPermissions), JsonOptions),
            ThirdPartyDependenciesJson = JsonSerializer.Serialize(NormalizeList(request.ThirdPartyDependencies), JsonOptions),
            DeliverablesJson = JsonSerializer.Serialize(NormalizeList(request.Deliverables), JsonOptions),
            ExclusionsJson = JsonSerializer.Serialize(NormalizeList(request.Exclusions), JsonOptions),
            SupportPolicy = request.SupportPolicy.Trim(), TestScope = request.TestScope.Trim(),
            RequiredCosts = request.RequiredCosts.Trim(), RollbackSteps = request.RollbackSteps.Trim(), RiskClassification = request.RiskClassification.Trim(),
            SellerRightsConfirmed = request.SellerRightsConfirmed, ContentSafetyConfirmed = request.ContentSafetyConfirmed,
            PricingModel = request.PricingModel.Trim().ToLowerInvariant(), PriceAmount = request.PriceAmount,
            Currency = request.Currency.Trim().ToUpperInvariant(), LicenseName = request.LicenseName.Trim(),
            LicenseTermsUrl = NormalizeUrl(request.LicenseTermsUrl), ReleaseNotes = request.ReleaseNotes.Trim(),
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.Products.Add(product);
        db.CatalogueListings.Add(listing);
        db.AuditEvents.Add(Audit(profile.TenantId, subject, "vendor.listing-created", product.Id.ToString(), now));
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException) { return Results.Conflict(new { error = "The product slug or listing identity already exists." }); }
        return Results.Created($"/api/vendor/listings/{product.Id}", ToResponse(listing, product, null));
    }

    private static async Task<IResult> UpdateListingAsync(Guid productId, VendorListingWriteRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        var subject = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject)) return Results.Unauthorized();
        var errors = ValidateListing(request);
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var row = await db.CatalogueListings.Join(db.Products, listing => listing.ProductId, product => product.Id,
            (listing, product) => new { listing, product })
            .SingleOrDefaultAsync(x => x.product.Id == productId && x.product.OwnerSubjectId == subject &&
                                       x.listing.ListingType == "third-party" && x.listing.VendorSubjectId == subject, token);
        if (row is null) return Results.NotFound();
        if (row.listing.SubmissionStatus == "pending")
            return Results.Conflict(new { error = "A listing under moderation cannot be edited." });
        var profile = await db.VendorProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.VendorSubjectId == subject, token);
        if (profile is null) return Results.Forbid();
        var now = DateTimeOffset.UtcNow;
        var listing = row.listing;
        row.product.Name = request.Name.Trim();
        row.product.Description = request.Description.Trim();
        row.product.UpdatedAtUtc = now;
        listing.Category = request.Category.Trim();
        listing.Summary = request.Summary.Trim();
        listing.TagsJson = JsonSerializer.Serialize(NormalizeList(request.Tags), JsonOptions);
        listing.ScreenshotsJson = JsonSerializer.Serialize(NormalizeList(request.Screenshots), JsonOptions);
        listing.DocumentationUrlsJson = JsonSerializer.Serialize(NormalizeList(request.DocumentationUrls), JsonOptions);
        listing.SupportedPlatformsJson = JsonSerializer.Serialize(NormalizeList(request.SupportedPlatforms), JsonOptions);
        listing.DependenciesJson = JsonSerializer.Serialize(NormalizeList(request.Dependencies), JsonOptions);
        listing.PrerequisitesJson = JsonSerializer.Serialize(NormalizeList(request.Prerequisites), JsonOptions);
        listing.CompatibilityJson = JsonSerializer.Serialize(NormalizeList(request.Compatibility), JsonOptions);
        listing.EvidenceUrlsJson = JsonSerializer.Serialize(NormalizeList(request.EvidenceUrls), JsonOptions);
        listing.RequiredPermissionsJson = JsonSerializer.Serialize(NormalizeList(request.RequiredPermissions), JsonOptions);
        listing.ThirdPartyDependenciesJson = JsonSerializer.Serialize(NormalizeList(request.ThirdPartyDependencies), JsonOptions);
        listing.DeliverablesJson = JsonSerializer.Serialize(NormalizeList(request.Deliverables), JsonOptions);
        listing.ExclusionsJson = JsonSerializer.Serialize(NormalizeList(request.Exclusions), JsonOptions);
        listing.SupportPolicy = request.SupportPolicy.Trim(); listing.TestScope = request.TestScope.Trim();
        listing.RequiredCosts = request.RequiredCosts.Trim(); listing.RollbackSteps = request.RollbackSteps.Trim(); listing.RiskClassification = request.RiskClassification.Trim();
        listing.SellerRightsConfirmed = request.SellerRightsConfirmed; listing.ContentSafetyConfirmed = request.ContentSafetyConfirmed;
        listing.PricingModel = request.PricingModel.Trim().ToLowerInvariant();
        listing.PriceAmount = request.PriceAmount;
        listing.Currency = request.Currency.Trim().ToUpperInvariant();
        listing.LicenseName = request.LicenseName.Trim();
        listing.LicenseTermsUrl = NormalizeUrl(request.LicenseTermsUrl);
        listing.ReleaseNotes = request.ReleaseNotes.Trim();
        listing.SubmissionStatus = "draft";
        listing.IsPublished = false;
        listing.UpdatedAtUtc = now;
        db.AuditEvents.Add(Audit(profile.TenantId, subject, "vendor.listing-updated", productId.ToString(), now));
        await db.SaveChangesAsync(token);
        return Results.Ok(ToResponse(listing, row.product, await LatestVersionAsync(db, productId, token)));
    }

    private static async Task<IResult> SubmitListingAsync(Guid productId, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        var subject = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject)) return Results.Unauthorized();
        var row = await db.CatalogueListings.Join(db.Products, listing => listing.ProductId, product => product.Id,
            (listing, product) => new { listing, product })
            .SingleOrDefaultAsync(x => x.product.Id == productId && x.product.OwnerSubjectId == subject &&
                                       x.listing.ListingType == "third-party" && x.listing.VendorSubjectId == subject, token);
        if (row is null) return Results.NotFound();
        if (row.listing.SubmissionStatus is "pending" or "approved")
            return Results.Conflict(new { error = "This listing is already public or awaiting moderation. Edit it first to create a new review submission." });
        if (row.product.LifecycleStatus != "published" ||
            !await db.ProductReleases.AnyAsync(x => x.ProductId == productId && x.Status == "published" && x.PublishedAtUtc != null, token))
            return Results.Conflict(new { error = "Publish a validated product release through Product Factory before submitting the listing for review." });
        if (!HasCompleteReviewMetadata(row.listing))
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["metadata"] = ["Complete prerequisites, compatibility, HTTPS evidence, permissions, third-party dependencies, deliverables, exclusions, support policy, test scope, required costs and rollback steps before submitting."]
            });
        var profile = await db.VendorProfiles.SingleOrDefaultAsync(x => x.VendorSubjectId == subject && x.IsPublic, token);
        if (profile is null) return Results.Forbid();

        var now = DateTimeOffset.UtcNow;
        row.listing.SubmissionStatus = "pending";
        row.listing.IsPublished = false;
        row.listing.UpdatedAtUtc = now;
        db.Approvals.Add(new PlatformApprovalRequest
        {
            Id = Guid.NewGuid(), TenantId = profile.TenantId, RequestedBySubjectId = subject,
            RequiredRole = "product-moderator", Action = "catalogue.listing", Resource = productId.ToString(),
            Reason = JsonSerializer.Serialize(new { productId, row.product.Slug, row.product.Name, row.listing.Category, row.listing.Summary }, JsonOptions),
            Status = "pending", CreatedAtUtc = now
        });
        db.AuditEvents.Add(Audit(profile.TenantId, subject, "vendor.listing-submitted", productId.ToString(), now));
        await db.SaveChangesAsync(token);
        return Results.Accepted($"/api/vendor/listings/{productId}", ToResponse(row.listing, row.product, await LatestVersionAsync(db, productId, token)));
    }

    private static async Task<IResult> GetPublicVendorAsync(string slug, PlatformDbContext db, CancellationToken token)
    {
        var profile = await db.VendorProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.Slug == slug && x.IsPublic, token);
        if (profile is null) return Results.NotFound();
        var rows = await db.CatalogueListings.AsNoTracking()
            .Where(x => x.ListingType == "third-party" && x.VendorSubjectId == profile.VendorSubjectId && x.IsPublished && x.SubmissionStatus == "approved" && x.PricingModel == "free" && (x.PriceAmount == null || x.PriceAmount == 0))
            .Join(db.Products.AsNoTracking(), listing => listing.ProductId, product => product.Id, (listing, product) => new { listing, product })
            .Where(x => x.product.LifecycleStatus == "published")
            .ToListAsync(token);
        var products = new List<VendorListingResponse>();
        foreach (var row in rows)
            products.Add(ToResponse(row.listing, row.product, await LatestVersionAsync(db, row.product.Id, token)));
        return Results.Ok(new PublicVendorProfileResponse(profile.Slug, profile.BusinessName, profile.Website, profile.Description, products));
    }

    private static VendorListingResponse ToResponse(CatalogueListing listing, ProductRecord product, string? version) =>
        new(product.Id, listing.Id, product.Slug, product.Name, product.Description, listing.Category, listing.Summary,
            listing.ListingType, listing.SubmissionStatus, listing.IsPublished,
            ReadList(listing.TagsJson), ReadList(listing.ScreenshotsJson), ReadList(listing.DocumentationUrlsJson),
            ReadList(listing.SupportedPlatformsJson), ReadList(listing.DependenciesJson), listing.PricingModel,
            listing.PriceAmount, listing.Currency, listing.LicenseName, listing.LicenseTermsUrl, listing.ReleaseNotes,
            ReadList(listing.PrerequisitesJson), ReadList(listing.CompatibilityJson), ReadList(listing.EvidenceUrlsJson),
            ReadList(listing.RequiredPermissionsJson), ReadList(listing.ThirdPartyDependenciesJson),
            ReadList(listing.DeliverablesJson), ReadList(listing.ExclusionsJson),
            listing.SupportPolicy, listing.TestScope, listing.RequiredCosts, listing.RollbackSteps, listing.RiskClassification,
            listing.SellerRightsConfirmed, listing.ContentSafetyConfirmed,
            product.LifecycleStatus, version, listing.UpdatedAtUtc);

    private static async Task<string?> LatestVersionAsync(PlatformDbContext db, Guid productId, CancellationToken token) =>
        await db.ProductReleases.AsNoTracking().Where(x => x.ProductId == productId && x.Status == "published" && x.PublishedAtUtc != null)
            .OrderByDescending(x => x.PublishedAtUtc).Select(x => x.Version).FirstOrDefaultAsync(token);

    private static bool HasCompleteReviewMetadata(CatalogueListing listing) =>
        ReadList(listing.PrerequisitesJson).Length > 0 &&
        ReadList(listing.CompatibilityJson).Length > 0 &&
        ReadList(listing.EvidenceUrlsJson).Length > 0 &&
        ReadList(listing.EvidenceUrlsJson).All(IsHttpsUrl) &&
        ReadList(listing.RequiredPermissionsJson).Length > 0 &&
        ReadList(listing.ThirdPartyDependenciesJson).Length > 0 &&
        ReadList(listing.DeliverablesJson).Length > 0 &&
        ReadList(listing.ExclusionsJson).Length > 0 &&
        !string.IsNullOrWhiteSpace(listing.SupportPolicy) &&
        !string.IsNullOrWhiteSpace(listing.TestScope) &&
        !string.IsNullOrWhiteSpace(listing.RequiredCosts) &&
        !string.IsNullOrWhiteSpace(listing.RollbackSteps) &&
        !string.IsNullOrWhiteSpace(listing.RiskClassification) &&
        listing.SellerRightsConfirmed && listing.ContentSafetyConfirmed;

    private static Dictionary<string, string[]> ValidateProfile(VendorProfileWriteRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.BusinessName) || request.BusinessName.Trim().Length > 160)
            errors["businessName"] = ["Business name is required and must not exceed 160 characters."];
        if (request.Website is not null && !IsHttpsUrl(request.Website))
            errors["website"] = ["Website must be a valid HTTPS URL."];
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 2000)
            errors["description"] = ["Description is required and must not exceed 2000 characters."];
        return errors;
    }

    private static Dictionary<string, string[]> ValidateListing(VendorListingWriteRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        void Add(string key, string message) => errors[key] = [message];
        void CheckList(string key, string[]? values, int maxCount, int maxLength, bool required)
        {
            if (values is null || values.Length > maxCount || (required && values.Length == 0) || values.Any(x => string.IsNullOrWhiteSpace(x) || x.Trim().Length > maxLength))
                Add(key, "This field requires valid values within the documented count and length limits.");
        }
        if (string.IsNullOrWhiteSpace(request.Slug) || request.Slug.Length > 120 ||
            request.Slug.Any(c => !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c != '-') ||
            request.Slug.StartsWith('-') || request.Slug.EndsWith('-') || request.Slug.Contains("--", StringComparison.Ordinal))
            Add("slug", "Slug must be a unique lowercase kebab-case identifier of at most 120 characters.");
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160) Add("name", "Name is required and must not exceed 160 characters.");
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 4000) Add("description", "Description is required and must not exceed 4000 characters.");
        if (string.IsNullOrWhiteSpace(request.Category) || request.Category.Trim().Length > 120) Add("category", "Category is required and must not exceed 120 characters.");
        if (string.IsNullOrWhiteSpace(request.Summary) || request.Summary.Trim().Length > 1000) Add("summary", "Summary is required and must not exceed 1000 characters.");
        if (request.Tags is null || request.Tags.Length > 30 || request.Tags.Any(x => string.IsNullOrWhiteSpace(x) || x.Trim().Length > 80)) Add("tags", "Provide at most 30 tags of 80 characters each.");
        if (request.Screenshots is null || request.Screenshots.Length > 10 || request.Screenshots.Any(x => !IsHttpsUrl(x))) Add("screenshots", "Screenshots must contain at most 10 HTTPS URLs.");
        if (request.DocumentationUrls is null || request.DocumentationUrls.Length > 20 || request.DocumentationUrls.Any(x => !IsHttpsUrl(x))) Add("documentationUrls", "Documentation must contain at most 20 HTTPS URLs.");
        if (request.SupportedPlatforms is null || request.SupportedPlatforms.Length > 20 || request.SupportedPlatforms.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 80)) Add("supportedPlatforms", "Provide at most 20 supported platform values.");
        if (request.Dependencies is null || request.Dependencies.Length > 30 || request.Dependencies.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 120)) Add("dependencies", "Provide at most 30 dependency values.");
        CheckList("prerequisites", request.Prerequisites, 30, 300, true);
        CheckList("compatibility", request.Compatibility, 30, 300, true);
        CheckList("requiredPermissions", request.RequiredPermissions, 30, 300, true);
        CheckList("thirdPartyDependencies", request.ThirdPartyDependencies, 30, 300, true);
        CheckList("deliverables", request.Deliverables, 30, 300, true);
        CheckList("exclusions", request.Exclusions, 30, 300, true);
        if (request.EvidenceUrls is null || request.EvidenceUrls.Length == 0 || request.EvidenceUrls.Length > 20 || request.EvidenceUrls.Any(x => !IsHttpsUrl(x)))
            Add("evidenceUrls", "Provide 1 to 20 HTTPS evidence URLs.");
        if (string.IsNullOrWhiteSpace(request.SupportPolicy) || request.SupportPolicy.Trim().Length > 2000) Add("supportPolicy", "Support policy is required (max 2000 characters).");
        if (string.IsNullOrWhiteSpace(request.TestScope) || request.TestScope.Trim().Length > 2000) Add("testScope", "Test scope is required (max 2000 characters).");
        if (string.IsNullOrWhiteSpace(request.RequiredCosts) || request.RequiredCosts.Trim().Length > 2000) Add("requiredCosts", "State required costs or explicitly enter None (max 2000 characters).");
        if (string.IsNullOrWhiteSpace(request.RollbackSteps) || request.RollbackSteps.Trim().Length > 4000) Add("rollbackSteps", "Rollback steps are required (max 4000 characters).");
        if (!request.SellerRightsConfirmed) Add("sellerRightsConfirmed", "Confirm that you own or are authorised to distribute all submitted materials.");
        if (!request.ContentSafetyConfirmed) Add("contentSafetyConfirmed", "Confirm that the package contains no secrets, customer data, private keys or unauthorised proprietary assets.");
        if (request.RiskClassification is not ("read-only" or "configuration-changing" or "infrastructure-changing" or "destructive")) Add("riskClassification", "Select a supported risk classification.");
        if (!PricingModels.Contains(request.PricingModel?.Trim().ToLowerInvariant() ?? string.Empty)) Add("pricingModel", "The Enginexa MVP accepts free listings only; paid pricing is disabled.");
        if (request.PriceAmount < 0) Add("priceAmount", "Price cannot be negative.");
        if (string.IsNullOrWhiteSpace(request.Currency) || request.Currency.Trim().Length != 3 || request.Currency.Any(c => !char.IsAsciiLetter(c))) Add("currency", "Currency must be a three-letter ISO currency code.");
        if (string.IsNullOrWhiteSpace(request.LicenseName) || request.LicenseName.Trim().Length > 120) Add("licenseName", "License name is required and must not exceed 120 characters.");
        if (request.LicenseTermsUrl is not null && !IsHttpsUrl(request.LicenseTermsUrl)) Add("licenseTermsUrl", "License terms URL must be HTTPS.");
        if (request.ReleaseNotes is null || request.ReleaseNotes.Length > 4000) Add("releaseNotes", "Release notes must not exceed 4000 characters.");
        var claimText = string.Join(" ", request.Name, request.Description, request.Summary, request.ReleaseNotes, request.SupportPolicy, request.TestScope, request.RequiredCosts, request.RollbackSteps);
        if (new[] { "production-ready", "production ready", "secure", "zero downtime", "zero-downtime" }.Any(claim => claimText.Contains(claim, StringComparison.OrdinalIgnoreCase)))
            Add("claims", "Remove unsubstantiated production-ready, secure or zero-downtime claims. State the tested scope and provide evidence instead.");
        if (request.PriceAmount is > 0) Add("priceAmount", "Paid pricing is disabled for the Enginexa MVP; free listings cannot have a positive price.");
        return errors;
    }

    private static List<string> NormalizeList(IEnumerable<string>? values) => (values ?? [])
        .Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static string[] ReadList(string json)
    {
        try { return JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    private static bool IsHttpsUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo);

    private static string? NormalizeUrl(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static PlatformAuditEvent Audit(Guid tenantId, string subject, string action, string target, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId == Guid.Empty ? null : tenantId,
        ActorUserId = Guid.TryParse(subject, out var id) ? id : null, Action = action,
        Target = target.Length > 160 ? target[..160] : target, Outcome = "succeeded", CreatedAtUtc = now
    };
}
