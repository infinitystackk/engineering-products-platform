using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class DataOpsDeploymentEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public DataOpsDeploymentEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Production_target_uses_isolated_state_key_and_requires_approval()
    {
        var (tenantId, projectId, environmentId) = await SeedAsync("production");
        using var request = Authenticated(HttpMethod.Post, "/api/dataops/deployment-targets", tenantId);
        request.Content = JsonContent.Create(new {
            projectId, environmentId, name = "production-aws",
            provider = "aws", ciProvider = "github-actions",
            oidcIssuer = "https://token.actions.githubusercontent.com",
            oidcSubject = "repo:acme/data-platform:environment:production",
            oidcAudience = "sts.amazonaws.com"
        });

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var target = await response.Content.ReadFromJsonAsync<TargetResponse>();
        Assert.NotNull(target);
        Assert.Equal("s3", target.StateBackend);
        Assert.True(target.RequireApproval);
        Assert.StartsWith($"dataops/{tenantId:N}/{projectId:N}/aws/production/", target.StateKey);
        Assert.Equal("github-actions", target.CiProvider);
    }

    [Fact]
    public async Task Target_rejects_wildcard_subject_and_invalid_oidc_issuer()
    {
        var (tenantId, projectId, environmentId) = await SeedAsync("dev");
        using var wildcard = Authenticated(HttpMethod.Post, "/api/dataops/deployment-targets", tenantId);
        wildcard.Content = JsonContent.Create(new {
            projectId, environmentId, name = "wildcard",
            provider = "aws", ciProvider = "github-actions",
            oidcIssuer = "https://token.actions.githubusercontent.com",
            oidcSubject = "repo:acme/data-platform:ref:refs/heads/*",
            oidcAudience = "sts.amazonaws.com"
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(wildcard)).StatusCode);

        using var wrongIssuer = Authenticated(HttpMethod.Post, "/api/dataops/deployment-targets", tenantId);
        wrongIssuer.Content = JsonContent.Create(new {
            projectId, environmentId, name = "wrong-issuer",
            provider = "aws", ciProvider = "github-actions",
            oidcIssuer = "https://attacker.example",
            oidcSubject = "repo:acme/data-platform:environment:dev",
            oidcAudience = "sts.amazonaws.com"
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(wrongIssuer)).StatusCode);
    }

    [Fact]
    public async Task Target_cannot_bind_an_environment_outside_the_selected_project()
    {
        var (tenantId, projectId, _) = await SeedAsync("dev");
        var (_, _, foreignEnvironmentId) = await SeedAsync("qa");
        using var request = Authenticated(HttpMethod.Post, "/api/dataops/deployment-targets", tenantId);
        request.Content = JsonContent.Create(new {
            projectId, environmentId = foreignEnvironmentId, name = "cross-project",
            provider = "azure", ciProvider = "github-actions",
            oidcIssuer = "https://token.actions.githubusercontent.com",
            oidcSubject = "repo:acme/data-platform:environment:dev",
            oidcAudience = "api://AzureADTokenExchange"
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(request)).StatusCode);
    }

    private async Task<(Guid TenantId, Guid ProjectId, Guid EnvironmentId)> SeedAsync(string tier)
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var environmentId = Guid.NewGuid();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Tenants.Add(new PlatformTenant {
            Id = tenantId, Name = "DataOps target test", Slug = $"dataops-target-{tenantId:N}",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        db.Projects.Add(new PlatformProject {
            Id = projectId, TenantId = tenantId, Slug = $"dataops-target-{tenantId:N}",
            Name = "DataOps target test", Status = "active",
            CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        db.Environments.Add(new PlatformEnvironment {
            Id = environmentId, ProjectId = projectId, Slug = tier, Name = tier,
            Tier = tier, Status = "active", CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return (tenantId, projectId, environmentId);
    }

    private static HttpRequestMessage Authenticated(HttpMethod method, string path, Guid tenantId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }

    private sealed record TargetResponse(Guid Id, Guid ProjectId, Guid EnvironmentId,
        string Name, string Provider, string CiProvider, string OidcIssuer, string OidcSubject,
        string OidcAudience, string StateBackend, string StateKey, bool RequireApproval,
        string Status, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);
}
