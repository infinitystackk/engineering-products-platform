using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class DataOpsEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public DataOpsEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Pipeline_validation_rejects_connectors_and_steps_without_an_execution_adapter()
    {
        var (tenantId, _) = await SeedProjectAsync();
        var invalidDefinition = ValidDefinition.Replace("\"connector\":\"postgres\"", "\"connector\":\"bigquery\"")
            .Replace("\"type\":\"sql\"", "\"type\":\"python\"");
        using var request = Authenticated(HttpMethod.Post, "/api/dataops/pipelines/validate", tenantId);
        request.Content = JsonContent.Create(new { definitionJson = invalidDefinition });
        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ValidationResponse>();
        Assert.NotNull(result);
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Pipeline_versions_are_immutable_and_scoped_to_the_tenant_project()
    {
        var (tenantId, projectId) = await SeedProjectAsync();
        using var create = Authenticated(HttpMethod.Post, "/api/dataops/pipelines", tenantId);
        create.Content = JsonContent.Create(new { projectId, slug = "daily-orders", name = "Daily orders", version = 1, definitionJson = ValidDefinition });
        var response = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var pipeline = await response.Content.ReadFromJsonAsync<PipelineResponse>();
        Assert.NotNull(pipeline);
        Assert.Equal("azure", pipeline.Provider);
        Assert.Equal("validated", pipeline.ValidationStatus);
        Assert.Equal(64, pipeline.DefinitionSha256.Length);

        using var duplicate = Authenticated(HttpMethod.Post, "/api/dataops/pipelines", tenantId);
        duplicate.Content = JsonContent.Create(new { projectId, slug = "daily-orders", name = "Daily orders", version = 1, definitionJson = ValidDefinition });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(duplicate)).StatusCode);

        using var secondVersion = Authenticated(HttpMethod.Post, "/api/dataops/pipelines", tenantId);
        secondVersion.Content = JsonContent.Create(new { projectId, slug = "daily-orders", name = "Daily orders", version = 2, definitionJson = ValidDefinition });
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(secondVersion)).StatusCode);

        using var list = Authenticated(HttpMethod.Get, $"/api/dataops/pipelines?projectId={projectId}", tenantId);
        var listed = await _client.SendAsync(list);
        listed.EnsureSuccessStatusCode();
        Assert.Equal(2, (await listed.Content.ReadFromJsonAsync<List<PipelineResponse>>() ?? []).Count);

        using var crossTenant = Authenticated(HttpMethod.Get, $"/api/dataops/pipelines?projectId={projectId}", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(crossTenant)).StatusCode);
    }

    [Fact]
    public async Task Pipeline_validation_rejects_inline_credentials_and_unknown_cloud()
    {
        var tenantId = Guid.NewGuid();
        const string invalid = """
        {"schemaVersion":"1.0","provider":"oracle","pipelineType":"batch",
         "source":{"connector":"postgres","dataset":"orders","secretRef":"source-db","password":"not-allowed"},
         "transformations":[],"destination":{"connector":"s3","dataset":"orders","secretRef":"target"},"qualityRules":[]}
        """;
        using var request = Authenticated(HttpMethod.Post, "/api/dataops/pipelines/validate", tenantId);
        request.Content = JsonContent.Create(System.Text.Json.JsonDocument.Parse(invalid).RootElement);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Pipeline_version_rejects_secret_reference_missing_from_the_current_tenant()
    {
        var (tenantId, projectId) = await SeedProjectAsync();
        using var request = Authenticated(HttpMethod.Post, "/api/dataops/pipelines", tenantId);
        request.Content = JsonContent.Create(new
        {
            projectId, slug = "foreign-secret-pipeline", name = "Foreign secret pipeline", version = 1,
            definitionJson = ValidDefinition.Replace("analytics-target", "secret-from-another-tenant", StringComparison.Ordinal)
        });
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pipeline_endpoints_require_tenant_admin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/dataops/pipelines?projectId=" + Guid.NewGuid());
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Roles", "vendor");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(request)).StatusCode);
    }

    private async Task<(Guid TenantId, Guid ProjectId)> SeedProjectAsync()
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Tenants.Add(new PlatformTenant
        {
            Id = tenantId, Name = "DataOps test", Slug = $"dataops-{tenantId:N}",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        db.Secrets.AddRange(
            new EngineeringProducts.Api.Secrets.Domain.PlatformSecret
            {
                Id = Guid.NewGuid(), TenantId = tenantId, Name = "sales-source",
                Ciphertext = "ciphertext", Nonce = "nonce", AuthenticationTag = "tag",
                CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            },
            new EngineeringProducts.Api.Secrets.Domain.PlatformSecret
            {
                Id = Guid.NewGuid(), TenantId = tenantId, Name = "analytics-target",
                Ciphertext = "ciphertext", Nonce = "nonce", AuthenticationTag = "tag",
                CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
        db.Projects.Add(new PlatformProject
        {
            Id = projectId, TenantId = tenantId, Slug = $"dataops-{tenantId:N}",
            Name = "DataOps test project", CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return (tenantId, projectId);
    }

    private static HttpRequestMessage Authenticated(HttpMethod method, string path, Guid tenantId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }

    private const string ValidDefinition = """
    {"schemaVersion":"1.0","provider":"azure","pipelineType":"batch",
     "source":{"connector":"postgres","dataset":"sales.orders","secretRef":"sales-source"},
     "transformations":[{"id":"clean-orders","type":"sql","query":"select * from sales.orders"}],
     "destination":{"connector":"postgres","dataset":"analytics.orders","secretRef":"analytics-target"},
     "qualityRules":[{"id":"order-id-required","type":"not-null","column":"order_id"}]}
    """;

    private sealed record ValidationResponse(bool IsValid, IReadOnlyList<string> Errors, string Provider, string PipelineType);

    private sealed record PipelineResponse(Guid Id, Guid ProjectId, string Slug, string Name,
        int Version, string Provider, string PipelineType, string DefinitionSha256,
        string ValidationStatus, DateTimeOffset CreatedAtUtc);
}
