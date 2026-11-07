using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Secrets.Application;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class IntegrationSecretEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public IntegrationSecretEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Tenant_secret_is_encrypted_and_can_be_referenced_by_integration_without_exposing_value()
    {
        var tenantId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.Add(new PlatformTenant
            {
                Id = tenantId, Name = "Secrets tenant", Slug = $"secrets-{tenantId:N}", CreatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        const string secretValue = "ghp-test-token-that-must-never-be-returned";
        using var createSecret = TenantRequest(HttpMethod.Post, "/api/secrets", tenantId);
        createSecret.Content = JsonContent.Create(new { name = "github-token", value = secretValue });
        using var secretResponse = await _client.SendAsync(createSecret);
        Assert.Equal(HttpStatusCode.Created, secretResponse.StatusCode);
        var responseBody = await secretResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain(secretValue, responseBody, StringComparison.Ordinal);
        using var secretDocument = JsonDocument.Parse(responseBody);
        var secretId = secretDocument.RootElement.GetProperty("id").GetGuid();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var stored = Assert.Single(db.Secrets.Where(x => x.Id == secretId));
            Assert.DoesNotContain(secretValue, stored.Ciphertext, StringComparison.Ordinal);
            var vault = scope.ServiceProvider.GetRequiredService<SecretVault>();
            Assert.Equal(secretValue, vault.Unprotect(tenantId, secretId,
                new ProtectedSecret(stored.Ciphertext, stored.Nonce, stored.AuthenticationTag, stored.KeyVersion)));
        }

        using var createIntegration = TenantRequest(HttpMethod.Post, "/api/integrations", tenantId);
        createIntegration.Content = JsonContent.Create(new
        {
            name = "GitHub production",
            provider = "github",
            credentialSecretId = secretId,
            configuration = new { baseUrl = "https://api.github.com" }
        });
        using var integrationResponse = await _client.SendAsync(createIntegration);
        Assert.Equal(HttpStatusCode.Created, integrationResponse.StatusCode);
        var integrationBody = await integrationResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain(secretValue, integrationBody, StringComparison.Ordinal);

        using var unsafeConfig = TenantRequest(HttpMethod.Post, "/api/integrations", tenantId);
        unsafeConfig.Content = JsonContent.Create(new
        {
            name = "Unsafe integration",
            provider = "github",
            credentialSecretId = secretId,
            configuration = new { accessToken = "do-not-store-here" }
        });
        using var unsafeResponse = await _client.SendAsync(unsafeConfig);
        Assert.Equal(HttpStatusCode.BadRequest, unsafeResponse.StatusCode);
    }

    [Fact]
    public async Task Integration_cannot_reference_another_tenants_secret()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var secretId = Guid.NewGuid();
        var vault = _factory.Services.GetRequiredService<SecretVault>();
        var envelope = vault.Protect(tenantA, secretId, "tenant-a-secret");

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Tenants.AddRange(
                new PlatformTenant { Id = tenantA, Name = "A", Slug = $"a-{tenantA:N}", CreatedAtUtc = now },
                new PlatformTenant { Id = tenantB, Name = "B", Slug = $"b-{tenantB:N}", CreatedAtUtc = now });
            db.Secrets.Add(new EngineeringProducts.Api.Secrets.Domain.PlatformSecret
            {
                Id = secretId, TenantId = tenantA, Name = "tenant-a-secret",
                Ciphertext = envelope.Ciphertext, Nonce = envelope.Nonce,
                AuthenticationTag = envelope.AuthenticationTag, KeyVersion = envelope.KeyVersion,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        using var request = TenantRequest(HttpMethod.Post, "/api/integrations", tenantB);
        request.Content = JsonContent.Create(new
        {
            name = "Cross-tenant",
            provider = "github",
            credentialSecretId = secretId,
            configuration = new { }
        });
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static HttpRequestMessage TenantRequest(HttpMethod method, string path, Guid tenantId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Tenant", tenantId.ToString());
        request.Headers.Add("X-Test-Roles", "tenant-admin");
        return request;
    }
}
