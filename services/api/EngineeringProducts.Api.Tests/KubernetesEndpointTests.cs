using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Kubernetes.Api;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class KubernetesEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public KubernetesEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }
    private readonly HttpClient _client;

    public KubernetesEndpointTests(TestingWebApplicationFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Cluster_registration_encrypts_credentials_and_is_tenant_scoped()
    {
        var tenantA = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant
            {
                Id = tenantA, Name = "Kubernetes Test Tenant", Slug = $"kube-{tenantA:N}",
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
            db.Projects.Add(new PlatformProject
            {
                Id = projectId, TenantId = tenantA, Name = "Kubernetes Project", Slug = $"kube-project-{tenantA:N}",
                CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        const string token = "do-not-return-this-service-account-token";
        using var create = Authenticated(HttpMethod.Post, "/api/kubernetes/clusters", tenantA);
        create.Content = JsonContent.Create(new CreateKubernetesClusterRequest(
            "dev-cluster", "https://cluster.example.test:6443", token, projectId));
        var token = "do-not-return-this-service-account-token";
        using var create = Authenticated(HttpMethod.Post, "/api/kubernetes/clusters", tenantA);
        create.Content = JsonContent.Create(new CreateKubernetesClusterRequest(
            "dev-cluster", "https://cluster.example.test:6443", token));

        var response = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payload = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(token, payload, StringComparison.Ordinal);
        Assert.DoesNotContain("credentialSecretId", payload, StringComparison.OrdinalIgnoreCase);
        var clusterId = (await response.Content.ReadFromJsonAsync<KubernetesClusterResponse>())!.Id;

        using var rotate = Authenticated(HttpMethod.Post, $"/api/kubernetes/clusters/{clusterId}/credentials", tenantA);
        rotate.Content = JsonContent.Create(new RotateKubernetesCredentialRequest("rotated-service-account-token"));
        var rotated = await _client.SendAsync(rotate);
        rotated.EnsureSuccessStatusCode();
        Assert.DoesNotContain("rotated-service-account-token", await rotated.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var listOwn = Authenticated(HttpMethod.Get, "/api/kubernetes/clusters", tenantA);
        var ownResponse = await _client.SendAsync(listOwn);
        ownResponse.EnsureSuccessStatusCode();
        var clusters = await ownResponse.Content.ReadFromJsonAsync<List<KubernetesClusterResponse>>();
        Assert.Single(clusters!);
        Assert.Equal("configured", clusters[0].Status);
        Assert.Equal(projectId, clusters[0].ProjectId);

        using var listOther = Authenticated(HttpMethod.Get, "/api/kubernetes/clusters", Guid.NewGuid());
        var otherResponse = await _client.SendAsync(listOther);
        otherResponse.EnsureSuccessStatusCode();
        Assert.Empty(await otherResponse.Content.ReadFromJsonAsync<List<KubernetesClusterResponse>>() ?? []);
    }

    [Fact]
    public async Task Disabled_cluster_cannot_be_reactivated_by_credential_rotation()
    {
        var tenantId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant
            {
                Id = tenantId, Name = "Disabled Kubernetes Tenant", Slug = $"disabled-kube-{tenantId:N}",
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        using var create = Authenticated(HttpMethod.Post, "/api/kubernetes/clusters", tenantId);
        create.Content = JsonContent.Create(new CreateKubernetesClusterRequest(
            "disabled-cluster", "https://cluster.example.test:6443", "initial-token-value"));
        var created = await _client.SendAsync(create);
        created.EnsureSuccessStatusCode();
        var clusterId = (await created.Content.ReadFromJsonAsync<KubernetesClusterResponse>())!.Id;

        using var disable = Authenticated(HttpMethod.Post, $"/api/kubernetes/clusters/{clusterId}/disable", tenantId);
        (await _client.SendAsync(disable)).EnsureSuccessStatusCode();

        using var rotate = Authenticated(HttpMethod.Post, $"/api/kubernetes/clusters/{clusterId}/credentials", tenantId);
        rotate.Content = JsonContent.Create(new RotateKubernetesCredentialRequest("replacement-token-value"));
        var response = await _client.SendAsync(rotate);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Cluster_registration_rejects_a_project_owned_by_another_tenant_or_missing()
    {
        var tenantId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant
            {
                Id = tenantId, Name = "Project Isolation Tenant", Slug = $"project-isolation-{tenantId:N}",
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        using var request = Authenticated(HttpMethod.Post, "/api/kubernetes/clusters", tenantId);
        request.Content = JsonContent.Create(new CreateKubernetesClusterRequest(
            "foreign-project-cluster", "https://cluster.example.test:6443", "token-value-for-test", Guid.NewGuid()));
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cluster_registration_rejects_unallowlisted_endpoint()
    {
        using var request = Authenticated(HttpMethod.Post, "/api/kubernetes/clusters", Guid.NewGuid());
        request.Content = JsonContent.Create(new CreateKubernetesClusterRequest(
            "bad-cluster", "https://unlisted.example.test:6443", "token-value"));
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Cluster_api_requires_tenant_admin_role()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/kubernetes/clusters");
        request.Headers.Add("X-Test-Subject", "read-only-user");
        request.Headers.Add("X-Test-Tenant", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Roles", "vendor");
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static HttpRequestMessage Authenticated(HttpMethod method, string path, Guid tenantId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }
}
