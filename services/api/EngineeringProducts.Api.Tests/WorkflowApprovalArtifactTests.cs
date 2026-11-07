using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class WorkflowApprovalArtifactTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public WorkflowApprovalArtifactTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Workflow_run_executes_notification_step_and_persists_job_result()
    {
        var tenantId = await CreateTenantAsync();
        var owner = Guid.NewGuid().ToString();
        using var create = TenantRequest(HttpMethod.Post, "/api/workflows", tenantId, owner);
        create.Content = JsonContent.Create(new
        {
            name = "Release notification",
            definition = new
            {
                schemaVersion = "1.0",
                steps = new[] { new { id = "notify", type = "notification.create", title = "Release complete", message = "The release workflow completed." } }
            }
        });
        using var created = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var workflowJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var workflowId = workflowJson.RootElement.GetProperty("id").GetGuid();

        using var run = TenantRequest(HttpMethod.Post, $"/api/workflows/{workflowId}/runs", tenantId, owner);
        using var accepted = await _client.SendAsync(run);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        using var jobJson = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync());
        var jobId = jobJson.RootElement.GetProperty("id").GetGuid();

        JsonDocument? finalJob = null;
        for (var attempt = 0; attempt < 50; attempt++)
        {
            using var getJob = TenantRequest(HttpMethod.Get, $"/api/jobs/{jobId}", tenantId, owner);
            using var response = await _client.SendAsync(getJob);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            finalJob?.Dispose();
            finalJob = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (finalJob.RootElement.GetProperty("status").GetString() == "completed") break;
            await Task.Delay(100);
        }

        Assert.NotNull(finalJob);
        Assert.Equal("completed", finalJob.RootElement.GetProperty("status").GetString());
        Assert.Contains("notificationsCreated", finalJob.RootElement.GetProperty("resultJson").GetString());

        using var getNotifications = TenantRequest(HttpMethod.Get, "/api/notifications", tenantId, owner);
        using var notificationsResponse = await _client.SendAsync(getNotifications);
        Assert.Equal(HttpStatusCode.OK, notificationsResponse.StatusCode);
        var notifications = await notificationsResponse.Content.ReadFromJsonAsync<List<NotificationDto>>();
        Assert.Contains(notifications!, item => item.Title == "Release complete" && item.Message == "The release workflow completed.");
        finalJob.Dispose();
    }

    [Fact]
    public async Task Approval_requires_a_different_tenant_admin_and_notifies_requester()
    {
        var tenantId = await CreateTenantAsync();
        var requester = Guid.NewGuid().ToString();
        var approver = Guid.NewGuid().ToString();

        using var create = TenantRequest(HttpMethod.Post, "/api/approvals", tenantId, requester);
        create.Content = JsonContent.Create(new { action = "deploy", resource = "production/api", reason = "Release candidate is ready." });
        using var created = await _client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var approvalId = json.RootElement.GetProperty("id").GetGuid();

        using var selfDecision = TenantRequest(HttpMethod.Post, $"/api/approvals/{approvalId}/decision", tenantId, requester);
        selfDecision.Content = JsonContent.Create(new { decision = "approved", reason = "I approve my own request." });
        using var selfResponse = await _client.SendAsync(selfDecision);
        Assert.Equal(HttpStatusCode.Forbidden, selfResponse.StatusCode);

        using var decision = TenantRequest(HttpMethod.Post, $"/api/approvals/{approvalId}/decision", tenantId, approver);
        decision.Content = JsonContent.Create(new { decision = "approved", reason = "Reviewed and approved." });
        using var decided = await _client.SendAsync(decision);
        Assert.Equal(HttpStatusCode.OK, decided.StatusCode);

        using var notificationsRequest = TenantRequest(HttpMethod.Get, "/api/notifications", tenantId, requester);
        using var notificationsResponse = await _client.SendAsync(notificationsRequest);
        var notifications = await notificationsResponse.Content.ReadFromJsonAsync<List<NotificationDto>>();
        Assert.Contains(notifications!, item => item.Title == "Approval approved");

        using var auditRequest = TenantRequest(HttpMethod.Get, "/api/audit?action=approval.approved", tenantId, approver);
        using var auditResponse = await _client.SendAsync(auditRequest);
        Assert.Equal(HttpStatusCode.OK, auditResponse.StatusCode);
        using var auditJson = JsonDocument.Parse(await auditResponse.Content.ReadAsStringAsync());
        Assert.Contains(auditJson.RootElement.EnumerateArray(),
            item => item.GetProperty("action").GetString() == "approval.approved");
    }

    [Fact]
    public async Task Artifact_upload_download_and_integrity_are_tenant_scoped()
    {
        var tenantId = await CreateTenantAsync();
        var otherTenant = await CreateTenantAsync();
        var payload = Encoding.UTF8.GetBytes("private tenant artifact payload");

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("deployment-bundle"), "name");
        form.Add(new StringContent("1.0.0"), "version");
        var file = new ByteArrayContent(payload);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        form.Add(file, "file", "bundle.zip");
        using var upload = TenantRequest(HttpMethod.Post, "/api/artifacts", tenantId, Guid.NewGuid().ToString());
        upload.Content = form;
        using var uploaded = await _client.SendAsync(upload);
        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        using var artifactJson = JsonDocument.Parse(await uploaded.Content.ReadAsStringAsync());
        var artifactId = artifactJson.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload)).ToLowerInvariant(),
            artifactJson.RootElement.GetProperty("sha256").GetString());

        using var download = TenantRequest(HttpMethod.Get, $"/api/artifacts/{artifactId}/download", tenantId, Guid.NewGuid().ToString());
        using var downloaded = await _client.SendAsync(download);
        Assert.Equal(HttpStatusCode.OK, downloaded.StatusCode);
        Assert.Equal(payload, await downloaded.Content.ReadAsByteArrayAsync());

        using var crossTenant = TenantRequest(HttpMethod.Get, $"/api/artifacts/{artifactId}/download", otherTenant, Guid.NewGuid().ToString());
        using var denied = await _client.SendAsync(crossTenant);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
    }

    [Fact]
    public async Task Baseline_policy_requires_approval_for_production_changes()
    {
        var tenantId = await CreateTenantAsync();
        using var request = TenantRequest(HttpMethod.Post, "/api/policies/evaluate", tenantId, Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(new { action = "deploy", environment = "production", resource = "payments/api" });
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("approval_required", json.RootElement.GetProperty("decision").GetString());
        Assert.True(json.RootElement.GetProperty("approvalRequired").GetBoolean());
    }

    private async Task<Guid> CreateTenantAsync()
    {
        var tenantId = Guid.NewGuid();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Tenants.Add(new PlatformTenant
        {
            Id = tenantId, Name = "Test tenant", Slug = $"tenant-{tenantId:N}", CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return tenantId;
    }

    private static HttpRequestMessage TenantRequest(HttpMethod method, string path, Guid tenantId, string subject)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", subject);
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }

    private sealed record NotificationDto(string Title, string Message);
}
