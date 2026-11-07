using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Identity.Api;
using EngineeringProducts.Api.Workspaces.Api;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class IdentityWorkspaceEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public IdentityWorkspaceEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Registration_creates_tenant_and_hashed_user_and_sets_http_only_session_cookie()
    {
        var email = $"identity-{Guid.NewGuid():N}@example.test";
        var response = await _client.PostAsJsonAsync("/api/identity/register", new
        {
            email,
            password = "StrongPassword123!",
            displayName = "Test User",
            tenantName = "Test Workspace"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("engineering_platform_session=", StringComparison.Ordinal) &&
                     value.Contains("httponly", StringComparison.OrdinalIgnoreCase));

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var user = Assert.Single(db.Users.Where(x => x.NormalizedEmail == email.ToUpperInvariant()));
        Assert.NotEqual("StrongPassword123!", user.PasswordHash);
        Assert.NotEqual(Guid.Empty, user.TenantId);
        Assert.True(db.Tenants.Any(x => x.Id == user.TenantId));
        Assert.Contains(db.AuditEvents, x => x.Action == "account.registered" && x.ActorUserId == user.Id);
    }

    [Fact]
    public async Task Workspace_project_and_environment_access_is_scoped_to_authenticated_tenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.AddRange(
                new PlatformTenant { Id = tenantId, Name = "Tenant A", Slug = $"tenant-a-{tenantId:N}", CreatedAtUtc = now },
                new PlatformTenant { Id = otherTenantId, Name = "Tenant B", Slug = $"tenant-b-{otherTenantId:N}", CreatedAtUtc = now });
            await db.SaveChangesAsync();
        }

        using var create = TenantRequest(HttpMethod.Post, "/api/workspaces/projects", tenantId);
        create.Content = JsonContent.Create(new { name = "Payments API", slug = "payments-api", description = "Tenant scoped project" });
        using var created = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var project = await created.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);

        using var sameTenantRead = TenantRequest(HttpMethod.Get, $"/api/workspaces/projects/{project.Id}", tenantId);
        using var sameTenantResponse = await _client.SendAsync(sameTenantRead);
        Assert.Equal(HttpStatusCode.OK, sameTenantResponse.StatusCode);

        using var crossTenantRead = TenantRequest(HttpMethod.Get, $"/api/workspaces/projects/{project.Id}", otherTenantId);
        using var crossTenantResponse = await _client.SendAsync(crossTenantRead);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantResponse.StatusCode);

        using var createEnvironment = TenantRequest(HttpMethod.Post, $"/api/workspaces/projects/{project.Id}/environments", tenantId);
        createEnvironment.Content = JsonContent.Create(new { name = "Production", tier = "production" });
        using var environmentResponse = await _client.SendAsync(createEnvironment);
        Assert.Equal(HttpStatusCode.Created, environmentResponse.StatusCode);
    }

    [Fact]
    public async Task Workspace_endpoints_reject_anonymous_requests()
    {
        var response = await _client.GetAsync("/api/workspaces/projects");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Profile_and_vendor_onboarding_are_persisted_and_scoped_to_the_authenticated_user()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.AddRange(
                new PlatformTenant { Id = tenantId, Name = "Vendor Tenant", Slug = $"vendor-{tenantId:N}", CreatedAtUtc = now },
                new PlatformTenant { Id = otherTenantId, Name = "Other Tenant", Slug = $"other-{otherTenantId:N}", CreatedAtUtc = now });
            db.Users.AddRange(
                new PlatformUser { Id = userId, TenantId = tenantId, Email = $"user-{userId:N}@example.test", NormalizedEmail = $"USER-{userId:N}@EXAMPLE.TEST", DisplayName = "Before", PasswordHash = "not-used", TenantRole = "tenant-admin", CreatedAtUtc = now, UpdatedAtUtc = now },
                new PlatformUser { Id = otherUserId, TenantId = otherTenantId, Email = $"user-{otherUserId:N}@example.test", NormalizedEmail = $"USER-{otherUserId:N}@EXAMPLE.TEST", DisplayName = "Other", PasswordHash = "not-used", TenantRole = "tenant-admin", CreatedAtUtc = now, UpdatedAtUtc = now });
            await db.SaveChangesAsync();
        }

        using var profile = TenantRequest(HttpMethod.Put, "/api/identity/profile", tenantId, userId);
        profile.Content = JsonContent.Create(new { displayName = "Updated Vendor" });
        using var profileResponse = await _client.SendAsync(profile);
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        var account = await profileResponse.Content.ReadFromJsonAsync<AccountResponse>();
        Assert.NotNull(account);
        Assert.Equal("Updated Vendor", account.DisplayName);
        Assert.Equal(userId, account.UserId);

        using var create = TenantRequest(HttpMethod.Post, "/api/identity/vendor-onboarding", tenantId, userId);
        create.Content = JsonContent.Create(new { businessName = "Example Engineering", website = "https://example.test", reason = "We publish verified engineering tools." });
        using var created = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var application = await created.Content.ReadFromJsonAsync<VendorOnboardingResponse>();
        Assert.NotNull(application);
        Assert.Equal("Example Engineering", application.BusinessName);
        Assert.Equal("pending", application.Status);

        using var sameUser = TenantRequest(HttpMethod.Get, "/api/identity/vendor-onboarding", tenantId, userId);
        using var sameUserResponse = await _client.SendAsync(sameUser);
        Assert.Equal(HttpStatusCode.OK, sameUserResponse.StatusCode);
        var persisted = await sameUserResponse.Content.ReadFromJsonAsync<VendorOnboardingResponse>();
        Assert.NotNull(persisted);
        Assert.Equal(application.Id, persisted.Id);
        Assert.Equal("https://example.test", persisted.Website);

        using var otherUser = TenantRequest(HttpMethod.Get, "/api/identity/vendor-onboarding", otherTenantId, otherUserId);
        using var otherUserResponse = await _client.SendAsync(otherUser);
        Assert.Equal(HttpStatusCode.NoContent, otherUserResponse.StatusCode);

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Contains(verifyDb.AuditEvents, x => x.TenantId == tenantId && x.ActorUserId == userId && x.Action == "account.profile-updated");
        Assert.Contains(verifyDb.AuditEvents, x => x.TenantId == tenantId && x.ActorUserId == userId && x.Action == "vendor.onboarding-requested");
    }

    [Fact]
    public async Task Profile_and_vendor_onboarding_endpoints_reject_anonymous_requests()
    {
        using var profile = await _client.PutAsync("/api/identity/profile", JsonContent.Create(new { displayName = "Not signed in" }));
        using var onboarding = await _client.PostAsync("/api/identity/vendor-onboarding", JsonContent.Create(new { businessName = "Example", website = "https://example.test", reason = "A valid reason." }));
        Assert.Equal(HttpStatusCode.Unauthorized, profile.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, onboarding.StatusCode);
    }

    private static HttpRequestMessage TenantRequest(HttpMethod method, string path, Guid tenantId, Guid? subjectId = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", (subjectId ?? Guid.NewGuid()).ToString());
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }
}
