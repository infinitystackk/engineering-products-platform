using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.IaC.Api;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class InfrastructureWorkspaceEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public InfrastructureWorkspaceEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Workspace_lifecycle_persists_configuration_and_is_tenant_scoped()
    {
        var tenantId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);

        using var create = Authenticated(HttpMethod.Post, "/api/iac/workspaces", tenantId);
        create.Content = JsonContent.Create(ValidRequest("network-dev"));
        var created = await _client.SendAsync(create);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var workspace = await created.Content.ReadFromJsonAsync<InfrastructureWorkspaceResponse>();
        Assert.NotNull(workspace);
        Assert.Equal("azure", workspace.Provider);
        Assert.Equal("dev", workspace.Environment);
        Assert.Equal(64, workspace.PackageSha256.Length);
        Assert.Equal("active", workspace.Status);
        Assert.Equal("10.40.1.0/24", workspace.Configuration.GetProperty("subnetCidr").GetString());

        using var listOwn = Authenticated(HttpMethod.Get, "/api/iac/workspaces", tenantId);
        var own = await _client.SendAsync(listOwn);
        own.EnsureSuccessStatusCode();
        Assert.Single(await own.Content.ReadFromJsonAsync<List<InfrastructureWorkspaceResponse>>() ?? []);

        using var listOther = Authenticated(HttpMethod.Get, "/api/iac/workspaces", Guid.NewGuid());
        var other = await _client.SendAsync(listOther);
        other.EnsureSuccessStatusCode();
        Assert.Empty(await other.Content.ReadFromJsonAsync<List<InfrastructureWorkspaceResponse>>() ?? []);

        using var archive = Authenticated(HttpMethod.Post, $"/api/iac/workspaces/{workspace.Id}/archive", tenantId);
        var archived = await _client.SendAsync(archive);
        Assert.Equal(HttpStatusCode.NoContent, archived.StatusCode);

        using var getArchived = Authenticated(HttpMethod.Get, $"/api/iac/workspaces/{workspace.Id}", tenantId);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(getArchived)).StatusCode);
    }

    [Fact]
    public async Task Workspace_rejects_invalid_network_configuration_and_foreign_project()
    {
        var tenantId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);

        var invalid = ValidRequest("invalid-network") with { SubnetCidr = "10.41.1.0/24" };
        using var invalidRequest = Authenticated(HttpMethod.Post, "/api/iac/workspaces", tenantId);
        invalidRequest.Content = JsonContent.Create(invalid);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(invalidRequest)).StatusCode);

        var foreignProjectId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        await SeedTenantAsync(otherTenantId, foreignProjectId);
        using var foreign = Authenticated(HttpMethod.Post, "/api/iac/workspaces", tenantId);
        foreign.Content = JsonContent.Create(ValidRequest("foreign-project") with { ProjectId = foreignProjectId });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(foreign)).StatusCode);
    }


    [Fact]
    public async Task Validation_request_creates_durable_pending_job_without_cloud_execution()
    {
        var tenantId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);

        using var create = Authenticated(HttpMethod.Post, "/api/iac/workspaces", tenantId);
        create.Content = JsonContent.Create(ValidRequest("network-validation"));
        var created = await _client.SendAsync(create);
        created.EnsureSuccessStatusCode();
        var workspace = await created.Content.ReadFromJsonAsync<InfrastructureWorkspaceResponse>();
        Assert.NotNull(workspace);

        using var queue = Authenticated(HttpMethod.Post,
            $"/api/iac/workspaces/{workspace.Id}/jobs/validate", tenantId);
        var accepted = await _client.SendAsync(queue);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var job = await accepted.Content.ReadFromJsonAsync<InfrastructureExecutionJobResponse>();
        Assert.NotNull(job);
        Assert.Equal(workspace.Id, job.WorkspaceId);
        Assert.Equal("validate", job.Operation);
        Assert.Equal("pending", job.Status);
        Assert.Equal(0, job.Attempts);

        using var duplicate = Authenticated(HttpMethod.Post,
            $"/api/iac/workspaces/{workspace.Id}/jobs/validate", tenantId);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(duplicate)).StatusCode);

        using var get = Authenticated(HttpMethod.Get,
            $"/api/iac/workspaces/{workspace.Id}/jobs/{job.Id}", tenantId);
        var fetched = await _client.SendAsync(get);
        fetched.EnsureSuccessStatusCode();
        var persisted = await fetched.Content.ReadFromJsonAsync<InfrastructureExecutionJobResponse>();
        Assert.NotNull(persisted);
        Assert.Equal(job.Id, persisted.Id);
        Assert.Equal("pending", persisted.Status);

        using var crossTenant = Authenticated(HttpMethod.Get,
            $"/api/iac/workspaces/{workspace.Id}/jobs/{job.Id}", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(crossTenant)).StatusCode);
    }

    [Fact]
    public async Task Workspace_api_requires_tenant_admin_role()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/iac/workspaces");
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Roles", "vendor");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(request)).StatusCode);
    }

    private async Task SeedTenantAsync(Guid tenantId, Guid? projectId = null)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Tenants.Add(new PlatformTenant
        {
            Id = tenantId,
            Name = "Infrastructure Workspace Test",
            Slug = $"iac-test-{tenantId:N}",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        if (projectId is Guid id)
        {
            db.Projects.Add(new PlatformProject
            {
                Id = id,
                TenantId = tenantId,
                Name = "Foreign project",
                Slug = $"foreign-{id:N}",
                CreatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });
        }
        await db.SaveChangesAsync();
    }

    private static InfrastructureWorkspaceRequest ValidRequest(string name) =>
        new(name, "azure", "dev", "platform-net", "eastus",
            "10.40.0.0/16", "10.40.1.0/24", false, null);

    private static HttpRequestMessage Authenticated(HttpMethod method, string path, Guid tenantId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }
}
