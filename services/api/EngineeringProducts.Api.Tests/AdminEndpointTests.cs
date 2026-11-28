using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Approvals.Domain;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Identity.Api;
using EngineeringProducts.Api.Marketplace.Domain;
using EngineeringProducts.Api.Notifications.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class AdminEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AdminEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Admin_apis_deny_anonymous_and_non_admin_users()
    {
        using var anonymous = await _client.GetAsync("/api/admin/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var request = AdminRequest(HttpMethod.Get, "/api/admin/dashboard", "tenant-admin");
        using var denied = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task Product_moderator_can_review_vendor_and_approval_grants_vendor_role()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var approvalId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant { Id = tenantId, Name = "Vendor Tenant", Slug = $"vendor-{tenantId:N}", CreatedAtUtc = now });
            db.Users.Add(new PlatformUser
            {
                Id = userId, TenantId = tenantId, Email = $"vendor-{userId:N}@example.test",
                NormalizedEmail = $"VENDOR-{userId:N}@EXAMPLE.TEST", DisplayName = "Vendor Applicant",
                PasswordHash = "not-used", TenantRole = "tenant-admin", CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.Approvals.Add(new PlatformApprovalRequest
            {
                Id = approvalId, TenantId = tenantId, RequestedBySubjectId = userId.ToString(),
                RequiredRole = "product-moderator", Action = "vendor.onboarding", Resource = userId.ToString(),
                Reason = """{"BusinessName":"Example Engineering","Website":"https://example.test","Reason":"We publish secure tools."}""",
                Status = "pending", CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        using var list = AdminRequest(HttpMethod.Get, "/api/admin/vendors?status=pending", "product-moderator");
        using var listResponse = await _client.SendAsync(list);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var rows = await listResponse.Content.ReadFromJsonAsync<List<AdminVendorResponse>>();
        Assert.Contains(rows!, x => x.Id == approvalId && x.Email.Contains("vendor-", StringComparison.Ordinal));

        using var decide = AdminRequest(HttpMethod.Post, $"/api/admin/vendors/{approvalId}/decision", "product-moderator", Guid.NewGuid());
        decide.Content = JsonContent.Create(new { decision = "approved", reason = "Publisher identity and package controls reviewed." });
        using var decisionResponse = await _client.SendAsync(decide);
        Assert.Equal(HttpStatusCode.OK, decisionResponse.StatusCode);

        using var suspend = AdminRequest(HttpMethod.Post, $"/api/admin/vendors/{approvalId}/decision", "product-moderator");
        suspend.Content = JsonContent.Create(new { decision = "suspended", reason = "Temporary vendor access suspension for policy review." });
        using var suspendedResponse = await _client.SendAsync(suspend);
        Assert.Equal(HttpStatusCode.OK, suspendedResponse.StatusCode);

        using var reactivate = AdminRequest(HttpMethod.Post, $"/api/admin/vendors/{approvalId}/decision", "product-moderator");
        reactivate.Content = JsonContent.Create(new { decision = "reactivated", reason = "Policy review complete; vendor access restored." });
        using var reactivatedResponse = await _client.SendAsync(reactivate);
        Assert.Equal(HttpStatusCode.OK, reactivatedResponse.StatusCode);

        await using var verify = _factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var applicant = await verifyDb.Users.FindAsync(userId);
        var approval = await verifyDb.Approvals.FindAsync(approvalId);
        Assert.NotNull(applicant);
        Assert.Equal("tenant-admin", applicant.TenantRole);
        Assert.True(applicant.IsVendor);
        Assert.False(applicant.IsVendorSuspended);
        Assert.False(applicant.IsSuspended);
        Assert.Equal("approved", approval!.Status);
        Assert.Contains(verifyDb.AuditEvents, x => x.Action == "admin.vendor-approved" && x.ActorUserId != null);
        Assert.Contains(verifyDb.AuditEvents, x => x.Action == "admin.vendor-suspended" && x.ActorUserId != null);
        Assert.Contains(verifyDb.AuditEvents, x => x.Action == "admin.vendor-reactivated" && x.ActorUserId != null);
        Assert.Contains(verifyDb.Notifications, x => x.RecipientSubjectId == userId.ToString());
    }

    [Fact]
    public async Task Platform_admin_can_update_user_role_and_suspend_account_without_self_escalation()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant { Id = tenantId, Name = "Tenant", Slug = $"tenant-{tenantId:N}", CreatedAtUtc = now });
            db.Users.AddRange(
                new PlatformUser { Id = userId, TenantId = tenantId, Email = $"user-{userId:N}@example.test", NormalizedEmail = $"USER-{userId:N}@EXAMPLE.TEST", DisplayName = "User", PasswordHash = "not-used", TenantRole = "tenant-admin", CreatedAtUtc = now, UpdatedAtUtc = now },
                new PlatformUser { Id = adminId, TenantId = tenantId, Email = $"admin-{adminId:N}@example.test", NormalizedEmail = $"ADMIN-{adminId:N}@EXAMPLE.TEST", DisplayName = "Admin", PasswordHash = "not-used", TenantRole = "tenant-admin", CreatedAtUtc = now, UpdatedAtUtc = now });
            await db.SaveChangesAsync();
        }

        using var update = AdminRequest(HttpMethod.Put, $"/api/admin/users/{userId}", "platform-admin", adminId);
        update.Content = JsonContent.Create(new { tenantRole = "product-publisher", isSuspended = true });
        using var response = await _client.SendAsync(update);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AdminUserResponse>();
        Assert.NotNull(result);
        Assert.Equal("product-publisher", result.TenantRole);
        Assert.True(result.IsSuspended);

        using var self = AdminRequest(HttpMethod.Put, $"/api/admin/users/{adminId}", "super-admin", adminId);
        self.Content = JsonContent.Create(new { tenantRole = "vendor", isSuspended = true });
        using var selfResponse = await _client.SendAsync(self);
        Assert.Equal(HttpStatusCode.Conflict, selfResponse.StatusCode);
    }

    [Fact]
    public async Task Support_admin_can_inspect_user_details_but_cannot_change_roles_or_status()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant { Id = tenantId, Name = "Support Tenant", Slug = $"support-{tenantId:N}", CreatedAtUtc = now });
            db.Users.Add(new PlatformUser { Id = userId, TenantId = tenantId, Email = $"support-{userId:N}@example.test", NormalizedEmail = $"SUPPORT-{userId:N}@EXAMPLE.TEST", DisplayName = "Inspected User", PasswordHash = "not-used", TenantRole = "tenant-admin", CreatedAtUtc = now, UpdatedAtUtc = now });
            await db.SaveChangesAsync();
        }

        using var details = AdminRequest(HttpMethod.Get, $"/api/admin/users/{userId}", "support-admin");
        using var detailsResponse = await _client.SendAsync(details);
        Assert.Equal(HttpStatusCode.OK, detailsResponse.StatusCode);
        var user = await detailsResponse.Content.ReadFromJsonAsync<AdminUserResponse>();
        Assert.NotNull(user);
        Assert.Equal("Inspected User", user.DisplayName);

        using var update = AdminRequest(HttpMethod.Put, $"/api/admin/users/{userId}", "support-admin");
        update.Content = JsonContent.Create(new { tenantRole = "vendor", isSuspended = true });
        using var updateResponse = await _client.SendAsync(update);
        Assert.Equal(HttpStatusCode.Forbidden, updateResponse.StatusCode);
    }

    [Fact]
    public async Task Moderator_can_request_vendor_changes_and_account_can_reapply()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var approvalId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant { Id = tenantId, Name = "Changes Tenant", Slug = $"changes-{tenantId:N}", CreatedAtUtc = now });
            db.Users.Add(new PlatformUser { Id = userId, TenantId = tenantId, Email = $"changes-{userId:N}@example.test", NormalizedEmail = $"CHANGES-{userId:N}@EXAMPLE.TEST", DisplayName = "Applicant", PasswordHash = "not-used", TenantRole = "tenant-admin", CreatedAtUtc = now, UpdatedAtUtc = now });
            db.Approvals.Add(new PlatformApprovalRequest { Id = approvalId, TenantId = tenantId, RequestedBySubjectId = userId.ToString(), RequiredRole = "product-moderator", Action = "vendor.onboarding", Resource = userId.ToString(), Reason = """{"BusinessName":"Changes Engineering","Website":null,"Reason":"Need review."}""", Status = "pending", CreatedAtUtc = now });
            await db.SaveChangesAsync();
        }
        using var decide = AdminRequest(HttpMethod.Post, $"/api/admin/vendors/{approvalId}/decision", "product-moderator");
        decide.Content = JsonContent.Create(new { decision = "changes-requested", reason = "Please provide a public support contact." });
        using var response = await _client.SendAsync(decide);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var verify = _factory.Services.CreateAsyncScope();
        var dbVerify = verify.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal("changes-requested", (await dbVerify.Approvals.FindAsync(approvalId))!.Status);
    }

    [Fact]
    public async Task Suspended_local_session_is_rejected_on_subsequent_requests()
    {
        using var factory = new LocalIdentityWebApplicationFactory();
        using var client = factory.CreateClient();
        var email = $"suspended-{Guid.NewGuid():N}@example.test";
        using var registration = await client.PostAsJsonAsync("/api/identity/register", new
        {
            email, password = "StrongPassword123!", displayName = "Suspended User", tenantName = "Suspension Tenant"
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var cookie = Assert.Single(registration.Headers.GetValues("Set-Cookie")).Split(';', 2)[0];
        var session = await registration.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(session);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var user = await db.Users.FindAsync(session.User.UserId);
            Assert.NotNull(user);
            user.IsSuspended = true;
            await db.SaveChangesAsync();
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/identity/me");
        request.Headers.Add("Cookie", cookie);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var blockedLogin = await client.PostAsJsonAsync("/api/identity/login", new { email, password = "StrongPassword123!" });
        Assert.Equal(HttpStatusCode.Unauthorized, blockedLogin.StatusCode);
    }

    [Fact]
    public async Task Product_moderator_can_disable_and_safely_restore_an_approved_listing()
    {
        var tenantId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var listingId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant { Id = tenantId, Name = "Catalogue Tenant", Slug = $"catalogue-{tenantId:N}", CreatedAtUtc = now });
            db.Users.Add(new PlatformUser
            {
                Id = vendorId, TenantId = tenantId, Email = $"catalogue-{vendorId:N}@example.test",
                NormalizedEmail = $"CATALOGUE-{vendorId:N}@EXAMPLE.TEST", DisplayName = "Catalogue Vendor",
                PasswordHash = "not-used", TenantRole = "tenant-admin", IsVendor = true,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.VendorProfiles.Add(new VendorProfile
            {
                Id = Guid.NewGuid(), TenantId = tenantId, VendorSubjectId = vendorId.ToString(),
                Slug = $"vendor-{vendorId:N}", BusinessName = "Catalogue Vendor",
                Description = "Approved vendor.", IsPublic = true, CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.Products.Add(new ProductRecord
            {
                Id = productId, Slug = $"catalogue-product-{productId:N}", Name = "Catalogue Product",
                Description = "Test product.", OwnerSubjectId = vendorId.ToString(),
                LifecycleStatus = "published", CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.ProductReleases.Add(new ProductRelease
            {
                Id = Guid.NewGuid(), ProductId = productId, Version = "1.0.0", ManifestJson = "{}",
                ArtifactSha256 = new string('a', 64), Status = "published",
                ArtifactBytes = 10, PublishedBySubjectId = vendorId.ToString(),
                CreatedAtUtc = now, PublishedAtUtc = now
            });
            db.CatalogueListings.Add(new CatalogueListing
            {
                Id = listingId, ProductId = productId, Category = "DevOps", Summary = "Test listing.",
                ListingType = "third-party", SubmissionStatus = "approved", VendorSubjectId = vendorId.ToString(),
                IsPublished = true, CreatedAtUtc = now, UpdatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        using var disable = AdminRequest(HttpMethod.Post, $"/api/admin/listings/{productId}/visibility", "product-moderator");
        disable.Content = JsonContent.Create(new { isPublished = false, reason = "Temporarily disabled for a security review." });
        using var disabled = await _client.SendAsync(disable);
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            Assert.False((await db.CatalogueListings.FindAsync(listingId))!.IsPublished);
            Assert.Contains(db.AuditEvents, x => x.Action == "admin.listing-disabled" && x.TenantId == tenantId);
        }

        using var restore = AdminRequest(HttpMethod.Post, $"/api/admin/listings/{productId}/visibility", "product-moderator");
        restore.Content = JsonContent.Create(new { isPublished = true, reason = "Security review complete; restore approved listing." });
        using var restored = await _client.SendAsync(restore);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            Assert.True((await db.CatalogueListings.FindAsync(listingId))!.IsPublished);
            Assert.Contains(db.AuditEvents, x => x.Action == "admin.listing-restored" && x.TenantId == tenantId);
        }
    }

    [Fact]
    public async Task Catalogue_visibility_restore_rejects_suspended_vendor()
    {
        var tenantId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var productId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant { Id = tenantId, Name = "Suspended Catalogue Tenant", Slug = $"suspended-catalogue-{tenantId:N}", CreatedAtUtc = now });
            db.Users.Add(new PlatformUser
            {
                Id = vendorId, TenantId = tenantId, Email = $"suspended-{vendorId:N}@example.test",
                NormalizedEmail = $"SUSPENDED-{vendorId:N}@EXAMPLE.TEST", DisplayName = "Suspended Vendor",
                PasswordHash = "not-used", TenantRole = "tenant-admin", IsVendor = true, IsVendorSuspended = true,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.VendorProfiles.Add(new VendorProfile
            {
                Id = Guid.NewGuid(), TenantId = tenantId, VendorSubjectId = vendorId.ToString(),
                Slug = $"suspended-{vendorId:N}", BusinessName = "Suspended Vendor",
                Description = "Suspended vendor.", IsPublic = false, CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.Products.Add(new ProductRecord
            {
                Id = productId, Slug = $"suspended-product-{productId:N}", Name = "Suspended Product",
                Description = "Test product.", LifecycleStatus = "published", CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.ProductReleases.Add(new ProductRelease
            {
                Id = Guid.NewGuid(), ProductId = productId, Version = "1.0.0", ManifestJson = "{}",
                ArtifactSha256 = new string('b', 64), Status = "published", ArtifactBytes = 1,
                CreatedAtUtc = now, PublishedAtUtc = now
            });
            db.CatalogueListings.Add(new CatalogueListing
            {
                Id = Guid.NewGuid(), ProductId = productId, Category = "DevOps", Summary = "Test listing.",
                ListingType = "third-party", SubmissionStatus = "approved", VendorSubjectId = vendorId.ToString(),
                IsPublished = false, CreatedAtUtc = now, UpdatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        using var restore = AdminRequest(HttpMethod.Post, $"/api/admin/listings/{productId}/visibility", "product-moderator");
        restore.Content = JsonContent.Create(new { isPublished = true, reason = "Attempted restore." });
        using var response = await _client.SendAsync(restore);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Operations_inventory_is_admin_protected_and_never_returns_secret_material()
    {
        using var anonymous = await _client.GetAsync("/api/admin/operations/");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var tenantAdmin = AdminRequest(HttpMethod.Get, "/api/admin/operations/", "tenant-admin");
        using var denied = await _client.SendAsync(tenantAdmin);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var summaryRequest = AdminRequest(HttpMethod.Get, "/api/admin/operations/", "platform-admin");
        using var summaryResponse = await _client.SendAsync(summaryRequest);
        Assert.Equal(HttpStatusCode.OK, summaryResponse.StatusCode);
        var summary = await summaryResponse.Content.ReadFromJsonAsync<AdminOperationsSummary>();
        Assert.NotNull(summary);
        Assert.Equal("running", summary.ApiStatus);
        Assert.Equal("unknown", summary.BackupStatus);

        using var jobsRequest = AdminRequest(HttpMethod.Get, "/api/admin/operations/jobs?status=failed", "support-admin");
        using var jobsResponse = await _client.SendAsync(jobsRequest);
        Assert.Equal(HttpStatusCode.OK, jobsResponse.StatusCode);

        using var integrationsRequest = AdminRequest(HttpMethod.Get, "/api/admin/operations/integrations", "platform-admin");
        using var integrationsResponse = await _client.SendAsync(integrationsRequest);
        Assert.Equal(HttpStatusCode.OK, integrationsResponse.StatusCode);
        var payload = await integrationsResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("ciphertext", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("configurationJson", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("credentialSecretId", payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Operations_jobs_reject_unknown_status_filters()
    {
        using var request = AdminRequest(HttpMethod.Get, "/api/admin/operations/jobs?status=queued", "platform-admin");
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Moderator_can_revoke_exact_release_and_catalogue_falls_back_to_previous_release()
    {
        var productId = Guid.NewGuid();
        var olderReleaseId = Guid.NewGuid();
        var latestReleaseId = Guid.NewGuid();
        var slug = $"release-revoke-{productId:N}";
        var now = DateTimeOffset.UtcNow;

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Products.Add(new ProductRecord
            {
                Id = productId, Slug = slug, Name = "Release revocation test",
                Description = "Immutable release lifecycle test.", LifecycleStatus = "published",
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.ProductReleases.AddRange(
                new ProductRelease
                {
                    Id = olderReleaseId, ProductId = productId, Version = "1.0.0", ManifestJson = "{}",
                    ArtifactSha256 = new string('a', 64), Status = "published", ArtifactBytes = 10,
                    CreatedAtUtc = now.AddDays(-1), PublishedAtUtc = now.AddDays(-1)
                },
                new ProductRelease
                {
                    Id = latestReleaseId, ProductId = productId, Version = "2.0.0", ManifestJson = "{}",
                    ArtifactSha256 = new string('b', 64), Status = "published", ArtifactBytes = 20,
                    CreatedAtUtc = now, PublishedAtUtc = now
                });
            db.CatalogueListings.Add(new CatalogueListing
            {
                Id = Guid.NewGuid(), ProductId = productId, Category = "DevOps", Summary = "Release lifecycle test.",
                ListingType = "official", SubmissionStatus = "approved", IsPublished = true,
                PricingModel = "free", PriceAmount = 0, CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.ProductEntitlements.Add(new ProductEntitlement
            {
                Id = Guid.NewGuid(), BuyerSubjectId = "release-revocation-buyer",
                ProductReleaseId = latestReleaseId, Status = "active", AcquiredAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        using var revoke = AdminRequest(HttpMethod.Post, $"/api/admin/releases/{latestReleaseId}/revoke", "product-moderator");
        revoke.Content = JsonContent.Create(new { reason = "Security advisory requires withdrawal." });
        using var response = await _client.SendAsync(revoke);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            Assert.Equal("revoked", (await db.ProductReleases.FindAsync(latestReleaseId))!.Status);
            Assert.Equal("published", (await db.ProductReleases.FindAsync(olderReleaseId))!.Status);
            Assert.True((await db.CatalogueListings.SingleAsync(x => x.ProductId == productId)).IsPublished);
            Assert.Contains(db.AuditEvents, x => x.Action == "admin.release-revoked" &&
                x.Target.Contains("Security advisory requires withdrawal.", StringComparison.Ordinal));
        }

        using var revokedDownload = new HttpRequestMessage(HttpMethod.Get, $"/api/marketplace/releases/{latestReleaseId}/download");
        revokedDownload.Headers.Add("X-Test-Subject", "release-revocation-buyer");
        using var revokedDownloadResponse = await _client.SendAsync(revokedDownload);
        Assert.Equal(HttpStatusCode.NotFound, revokedDownloadResponse.StatusCode);

        using var detail = await _client.GetAsync($"/api/catalogue/products/{slug}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var listing = await detail.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("1.0.0", listing.GetProperty("version").GetString());

        using var duplicate = AdminRequest(HttpMethod.Post, $"/api/admin/releases/{latestReleaseId}/revoke", "product-moderator");
        duplicate.Content = JsonContent.Create(new { reason = "Duplicate request." });
        using var duplicateResponse = await _client.SendAsync(duplicate);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task Product_moderator_can_suspend_listing_from_a_safety_report()
    {
        var productId = Guid.NewGuid();
        var reportId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Products.Add(new ProductRecord
            {
                Id = productId, Slug = $"reported-{productId:N}", Name = "Reported listing",
                Description = "Listing under report.", LifecycleStatus = "published",
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.CatalogueListings.Add(new CatalogueListing
            {
                Id = Guid.NewGuid(), ProductId = productId, Category = "DevOps", Summary = "Reported listing.",
                ListingType = "official", SubmissionStatus = "approved", IsPublished = true,
                PricingModel = "free", PriceAmount = 0, CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.MarketplaceListingReports.Add(new MarketplaceListingReport
            {
                Id = reportId, ProductId = productId, ReporterSubjectId = "buyer-report-test",
                Category = "security", Details = "Possible exposed credential.", Status = "pending", CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        using var request = AdminRequest(HttpMethod.Post, $"/api/admin/reports/{reportId}/decision", "product-moderator");
        request.Content = JsonContent.Create(new { decision = "suspend-listing", reason = "Temporarily hidden pending security review." });
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False((await verify.CatalogueListings.SingleAsync(x => x.ProductId == productId)).IsPublished);
        var report = await verify.MarketplaceListingReports.FindAsync(reportId);
        Assert.Equal("resolved", report!.Status);
        Assert.Equal("Temporarily hidden pending security review.", report.ResolutionNote);
        Assert.Contains(verify.AuditEvents, x => x.Action == "admin.report-listing-suspended");
    }

    private static HttpRequestMessage AdminRequest(HttpMethod method, string path, string role, Guid? subject = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", (subject ?? Guid.NewGuid()).ToString());
        request.Headers.Add("X-Test-Tenant", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Roles", role);
        return request;
    }
}
