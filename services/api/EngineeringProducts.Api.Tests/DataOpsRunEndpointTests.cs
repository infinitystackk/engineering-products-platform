using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.DataOps.Domain;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class DataOpsRunEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public DataOpsRunEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Run_is_queued_idempotently_and_scoped_to_tenant()
    {
        var (tenantId, pipelineId, environmentId) = await SeedAsync("dev");
        using var first = Authenticated(HttpMethod.Post, $"/api/dataops/pipelines/{pipelineId}/runs", tenantId);
        first.Content = JsonContent.Create(new { environmentId, idempotencyKey = "daily-orders-dev-001" });
        var response = await _client.SendAsync(first);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var run = await response.Content.ReadFromJsonAsync<RunResponse>();
        Assert.NotNull(run);
        Assert.Equal("queued", run.Status);

        using var duplicate = Authenticated(HttpMethod.Post, $"/api/dataops/pipelines/{pipelineId}/runs", tenantId);
        duplicate.Content = JsonContent.Create(new { environmentId, idempotencyKey = "daily-orders-dev-001" });
        var duplicateResponse = await _client.SendAsync(duplicate);
        Assert.Equal(HttpStatusCode.OK, duplicateResponse.StatusCode);
        var same = await duplicateResponse.Content.ReadFromJsonAsync<RunResponse>();
        Assert.Equal(run.Id, same!.Id);

        using var cancel = Authenticated(HttpMethod.Post, $"/api/dataops/runs/{run.Id}/cancel", tenantId);
        var cancelResponse = await _client.SendAsync(cancel);
        Assert.Equal(HttpStatusCode.OK, cancelResponse.StatusCode);
        var cancelled = await cancelResponse.Content.ReadFromJsonAsync<RunResponse>();
        Assert.Equal("cancelled", cancelled!.Status);

        using var history = Authenticated(HttpMethod.Get, $"/api/dataops/pipelines/{pipelineId}/runs", tenantId);
        var historyResponse = await _client.SendAsync(history);
        historyResponse.EnsureSuccessStatusCode();
        Assert.Single(await historyResponse.Content.ReadFromJsonAsync<List<RunResponse>>() ?? []);

        using var crossTenant = Authenticated(HttpMethod.Get, $"/api/dataops/runs/{run.Id}", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(crossTenant)).StatusCode);
    }

    [Fact]
    public async Task Production_pipeline_runs_are_blocked_until_approval_integration_exists()
    {
        var (tenantId, pipelineId, environmentId) = await SeedAsync("production");
        using var request = Authenticated(HttpMethod.Post, $"/api/dataops/pipelines/{pipelineId}/runs", tenantId);
        request.Content = JsonContent.Create(new { environmentId, idempotencyKey = "daily-orders-prod-001" });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(request)).StatusCode);
    }

    private async Task<(Guid TenantId, Guid PipelineId, Guid EnvironmentId)> SeedAsync(string tier)
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var environmentId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Tenants.Add(new PlatformTenant {
            Id = tenantId, Name = "DataOps run test", Slug = $"dataops-run-{tenantId:N}",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        db.Projects.Add(new PlatformProject {
            Id = projectId, TenantId = tenantId, Slug = $"dataops-run-{tenantId:N}",
            Name = "DataOps run test", Status = "active",
            CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        db.Environments.Add(new PlatformEnvironment {
            Id = environmentId, ProjectId = projectId, Slug = tier, Name = tier,
            Tier = tier, Status = "active", CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        db.DataOpsPipelineVersions.Add(new DataOpsPipelineVersion {
            Id = pipelineId, TenantId = tenantId, ProjectId = projectId, Slug = "daily-orders",
            Name = "Daily orders", Version = 1, Provider = "azure", PipelineType = "batch",
            DefinitionJson = "{}", DefinitionSha256 = new string('a', 64),
            ValidationStatus = "validated", CreatedBySubjectId = Guid.NewGuid().ToString(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return (tenantId, pipelineId, environmentId);
    }

    private static HttpRequestMessage Authenticated(HttpMethod method, string path, Guid tenantId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }

    private sealed record RunResponse(Guid Id, Guid PipelineVersionId, Guid EnvironmentId,
        string Status, int Attempts, long RowsRead, long RowsWritten, string QualityResultsJson,
        string? ResultJson, string? Error, DateTimeOffset CreatedAtUtc,
        DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc);
}
