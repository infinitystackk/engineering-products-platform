using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Artifacts.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.MLOps.Application;
using EngineeringProducts.Api.Workspaces.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class MLOpsEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public MLOpsEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Model_versions_are_immutable_and_tenant_scoped_to_registered_artifacts()
    {
        var seeded = await SeedProjectAsync();
        using var create = Authenticated(HttpMethod.Post, "/api/mlops/models", seeded.TenantId);
        create.Content = JsonContent.Create(new
        {
            projectId = seeded.ProjectId, artifactId = seeded.ModelArtifactId,
            slug = "fraud-detection", name = "Fraud detection", version = 1,
            framework = "pytorch", task = "classification", modelFormat = "pytorch",
            metadataJson = """{"pythonVersion":"3.12","gitRevision":"abc123"}"""
        });
        var response = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var model = await response.Content.ReadFromJsonAsync<ModelResponse>();
        Assert.NotNull(model);
        Assert.Equal(seeded.ModelArtifactSha, model.ArtifactSha256);

        using var duplicate = Authenticated(HttpMethod.Post, "/api/mlops/models", seeded.TenantId);
        duplicate.Content = JsonContent.Create(new
        {
            projectId = seeded.ProjectId, artifactId = seeded.ModelArtifactId,
            slug = "fraud-detection", name = "Fraud detection", version = 1,
            framework = "pytorch", task = "classification", modelFormat = "pytorch", metadataJson = "{}"
        });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(duplicate)).StatusCode);

        using var foreign = Authenticated(HttpMethod.Get, $"/api/mlops/models/{model.Id}", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(foreign)).StatusCode);
    }

    [Fact]
    public async Task Model_registration_rejects_secret_material_in_metadata()
    {
        var seeded = await SeedProjectAsync();
        using var request = Authenticated(HttpMethod.Post, "/api/mlops/models", seeded.TenantId);
        request.Content = JsonContent.Create(new
        {
            projectId = seeded.ProjectId, artifactId = seeded.ModelArtifactId,
            slug = "fraud-detection", name = "Fraud detection", version = 1,
            framework = "pytorch", task = "classification", modelFormat = "pytorch",
            metadataJson = """{"nested":{"api_key":"must-not-be-stored"}}"""
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(request)).StatusCode);
        Assert.False(MLOpsModelValidator.Validate("pytorch", "classification", "pytorch", """{"password":"no"}""").IsValid);
        Assert.False(MLOpsModelValidator.Validate("pytorch", "classification", "joblib", "{}").IsValid);
        Assert.False(MLOpsModelValidator.Validate("pytorch", "classification", "pytorch", """{"nested":[[{"api_key":"no"}]]}""").IsValid);
    }

    [Fact]
    public async Task Staging_requires_recorded_evaluation_and_production_promotion_is_blocked()
    {
        var seeded = await SeedProjectAsync();
        var modelId = await CreateModelAsync(seeded);
        using var earlyPromotion = Authenticated(HttpMethod.Post, $"/api/mlops/models/{modelId}/promotions", seeded.TenantId);
        earlyPromotion.Content = JsonContent.Create(new { environmentId = seeded.StagingEnvironmentId, stage = "staging" });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(earlyPromotion)).StatusCode);

        using var evaluation = Authenticated(HttpMethod.Post, $"/api/mlops/models/{modelId}/evaluations", seeded.TenantId);
        evaluation.Content = JsonContent.Create(new
        {
            reportArtifactId = seeded.ReportArtifactId,
            datasetFingerprint = new string('a', 64),
            evaluator = "evaluation-suite/1.0",
            metricsJson = """{"accuracy":0.94,"f1":0.91}"""
        });
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(evaluation)).StatusCode);

        using var promotion = Authenticated(HttpMethod.Post, $"/api/mlops/models/{modelId}/promotions", seeded.TenantId);
        promotion.Content = JsonContent.Create(new { environmentId = seeded.StagingEnvironmentId, stage = "staging" });
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(promotion)).StatusCode);

        using var production = Authenticated(HttpMethod.Post, $"/api/mlops/models/{modelId}/promotions", seeded.TenantId);
        production.Content = JsonContent.Create(new { environmentId = Guid.NewGuid(), stage = "production" });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(production)).StatusCode);
    }

    private async Task<Guid> CreateModelAsync(SeededProject seeded)
    {
        using var request = Authenticated(HttpMethod.Post, "/api/mlops/models", seeded.TenantId);
        request.Content = JsonContent.Create(new
        {
            projectId = seeded.ProjectId, artifactId = seeded.ModelArtifactId,
            slug = "fraud-detection", name = "Fraud detection", version = 1,
            framework = "pytorch", task = "classification", modelFormat = "pytorch", metadataJson = "{}"
        });
        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ModelResponse>())!.Id;
    }

    private async Task<SeededProject> SeedProjectAsync()
    {
        var tenantId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var modelArtifactId = Guid.NewGuid();
        var reportArtifactId = Guid.NewGuid();
        var stagingEnvironmentId = Guid.NewGuid();
        var modelSha = new string('b', 64);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Tenants.Add(new PlatformTenant { Id = tenantId, Name = "MLOps test", Slug = $"mlops-{tenantId:N}", CreatedAtUtc = DateTimeOffset.UtcNow });
        db.Projects.Add(new PlatformProject
        {
            Id = projectId, TenantId = tenantId, Slug = $"mlops-{tenantId:N}", Name = "MLOps test project",
            CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        db.Environments.Add(new PlatformEnvironment
        {
            Id = stagingEnvironmentId, ProjectId = projectId, Slug = "staging", Name = "Staging", Tier = "staging",
            CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
        });
        db.Artifacts.AddRange(
            new PlatformArtifact { Id = modelArtifactId, TenantId = tenantId, Name = "fraud-model", Version = "1", ContentType = "application/octet-stream", Sha256 = modelSha, ByteLength = 1024, StorageKey = "test/model", CreatedBySubjectId = "test", CreatedAtUtc = DateTimeOffset.UtcNow },
            new PlatformArtifact { Id = reportArtifactId, TenantId = tenantId, Name = "evaluation-report", Version = "1", ContentType = "application/octet-stream", Sha256 = new string('c', 64), ByteLength = 128, StorageKey = "test/report", CreatedBySubjectId = "test", CreatedAtUtc = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return new SeededProject(tenantId, projectId, modelArtifactId, reportArtifactId, stagingEnvironmentId, modelSha);
    }

    private static HttpRequestMessage Authenticated(HttpMethod method, string path, Guid tenantId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }

    private sealed record SeededProject(Guid TenantId, Guid ProjectId, Guid ModelArtifactId, Guid ReportArtifactId, Guid StagingEnvironmentId, string ModelArtifactSha);
    private sealed record ModelResponse(Guid Id, Guid ProjectId, Guid ArtifactId, string Slug, string Name, int Version, string Framework, string Task, string ModelFormat, string ArtifactSha256, string MetadataJson, DateTimeOffset CreatedAtUtc);
}
