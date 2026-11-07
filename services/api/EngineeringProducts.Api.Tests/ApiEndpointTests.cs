using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EngineeringProducts.Api.Catalogue.Contracts;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Products.Factory;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class ApiEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

  public ApiEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Root_returns_service_information()
    {
        var response = await _client.GetAsync("/");
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<ServiceInfo>();
        Assert.NotNull(payload);
        Assert.Equal("Engineering Products Platform API", payload.Name);
        Assert.Equal("running", payload.Status);
    }

    [Fact]
    public async Task Liveness_is_healthy_independently_of_database_readiness()
    {
        var response = await _client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Catalogue_list_returns_empty_collection_for_category_without_products()
    {
        var response = await _client.GetAsync("/api/catalogue/products?category=no-products-in-this-category");
        response.EnsureSuccessStatusCode();

        var products = await response.Content.ReadFromJsonAsync<List<CatalogueProductResponse>>();
        Assert.NotNull(products);
        Assert.Empty(products);
    }

    [Fact]
    public async Task Catalogue_returns_latest_published_release_only()
    {
        var now = DateTimeOffset.UtcNow;
        var productId = Guid.NewGuid();
        var slug = $"test-product-{Guid.NewGuid():N}";
        var category = $"test-category-{Guid.NewGuid():N}";

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var product = new ProductRecord
            {
                Id = productId,
                Slug = slug,
                Name = "Catalogue integration test product",
                Description = "Created by the API integration test.",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            db.Products.Add(product);
            db.ProductReleases.AddRange(
                new ProductRelease
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    Version = "1.0.0",
                    ManifestJson = "{}",
                    ArtifactSha256 = new string('a', 64),
                    Status = "published",
                    CreatedAtUtc = now.AddDays(-2),
                    PublishedAtUtc = now.AddDays(-2)
                },
                new ProductRelease
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    Version = "1.1.0",
                    ManifestJson = "{}",
                    ArtifactSha256 = new string('b', 64),
                    Status = "published",
                    CreatedAtUtc = now,
                    PublishedAtUtc = now
                });
            db.CatalogueListings.Add(new CatalogueListing
            {
                Id = Guid.NewGuid(),
                ProductId = productId,
                Category = category,
                Summary = "Test product listing",
                IsPublished = true,
                SortOrder = 1,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });

            await db.SaveChangesAsync();
        }

        var response = await _client.GetAsync($"/api/catalogue/products?category={category}");
        response.EnsureSuccessStatusCode();

        var products = await response.Content.ReadFromJsonAsync<List<CatalogueProductResponse>>();
        var result = Assert.Single(products!);
        Assert.Equal(slug, result.Slug);
        Assert.Equal("1.1.0", result.Version);

        var detail = await _client.GetFromJsonAsync<CatalogueProductResponse>($"/api/catalogue/products/{slug}");
        Assert.NotNull(detail);
        Assert.Equal("1.1.0", detail.Version);
    }

    [Fact]
    public async Task Catalogue_detail_returns_not_found_for_unknown_slug()
    {
        var response = await _client.GetAsync("/api/catalogue/products/not-a-real-product");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Readiness_is_healthy_when_postgres_is_reachable()
    {
        var response = await _client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }


    [Fact]
    public async Task Product_factory_template_validation_accepts_allowlisted_template()
    {
        const string template = """
        {
          "schemaVersion": "1.0",
          "templateId": "test-template",
          "templateVersion": "1.0.0",
          "name": "Test Template",
          "description": "A test template for API validation.",
          "parameters": [],
          "buildSteps": [
            { "tool": "archive", "operation": "package", "arguments": ["deterministic-zip"] }
          ]
        }
        """;

        var response = await _client.PostAsync(
            "/api/product-factory/templates/validate",
            new StringContent(template, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Product_factory_template_validation_rejects_unapproved_tool()
    {
        const string template = """
        {
          "schemaVersion": "1.0",
          "templateId": "test-template",
          "templateVersion": "1.0.0",
          "name": "Test Template",
          "description": "A test template for API validation.",
          "parameters": [],
          "buildSteps": [
            { "tool": "bash", "operation": "package", "arguments": ["curl", "example"] }
          ]
        }
        """;

        var response = await _client.PostAsync(
            "/api/product-factory/templates/validate",
            new StringContent(template, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }


    [Fact]
    public async Task Devops_pipeline_validation_accepts_federated_multi_environment_plan()
    {
        const string plan = """
        {
          "schemaVersion": "1.0",
          "pipelineId": "platform-release",
          "provider": "github-actions",
          "environments": [
            { "name": "dev", "approvalRequired": false, "credentialMode": "oidc" },
            { "name": "production", "approvalRequired": true, "credentialMode": "workload-identity" }
          ],
          "stages": [
            { "name": "validate", "type": "validate", "enabled": true },
            { "name": "build", "type": "build", "enabled": true },
            { "name": "scan", "type": "scan", "enabled": true },
            { "name": "deploy-production", "type": "deploy", "environment": "production", "enabled": true }
          ]
        }
        """;

        var response = await _client.PostAsync(
            "/api/devops/pipelines/validate",
            new StringContent(plan, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Devops_pipeline_validation_rejects_production_without_approval()
    {
        const string plan = """
        {
          "schemaVersion": "1.0",
          "pipelineId": "platform-release",
          "provider": "azure-devops",
          "environments": [
            { "name": "production", "approvalRequired": false, "credentialMode": "oidc" }
          ],
          "stages": [
            { "name": "validate", "type": "validate", "enabled": true },
            { "name": "deploy-production", "type": "deploy", "environment": "production", "enabled": true }
          ]
        }
        """;

        var response = await _client.PostAsync(
            "/api/devops/pipelines/validate",
            new StringContent(plan, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }


    [Fact]
    public async Task Infrastructure_plan_validation_accepts_federated_cloud_plan()
    {
        const string plan = """
        {
          "schemaVersion": "1.0",
          "planId": "dev-azure-network",
          "provider": "azure",
          "environment": "dev",
          "moduleId": "network-baseline",
          "state": {
            "backend": "remote",
            "encryptionEnabled": true,
            "lockingEnabled": true,
            "key": "engineering/dev/azure/network.tfstate"
          },
          "identityMode": "oidc",
          "approvalRequired": false,
          "resourceTypes": ["network", "container-registry"]
        }
        """;

        var response = await _client.PostAsync(
            "/api/iac/plans/validate",
            new StringContent(plan, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Infrastructure_plan_validation_rejects_unencrypted_state()
    {
        const string plan = """
        {
          "schemaVersion": "1.0",
          "planId": "prod-aws-network",
          "provider": "aws",
          "environment": "production",
          "moduleId": "network-baseline",
          "state": {
            "backend": "remote",
            "encryptionEnabled": false,
            "lockingEnabled": true,
            "key": "engineering/production/aws/network.tfstate"
          },
          "identityMode": "oidc",
          "approvalRequired": true,
          "resourceTypes": ["network"]
        }
        """;

        var response = await _client.PostAsync(
            "/api/iac/plans/validate",
            new StringContent(plan, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed record ServiceInfo(string Name, string Status);
}

public sealed class TestingWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _artifactRoot = Path.Combine(
        Path.GetTempPath(), "engineering-products-api-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ArtifactStorage:RootPath"] = _artifactRoot,
                ["Secrets:EncryptionKey"] = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=",
                ["Kubernetes:AllowedHosts:0"] = "cluster.example.test"
            }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ProductPackageInspectionOptions>();
            services.AddSingleton(new ProductPackageInspectionOptions { MaxPackageBytes = 1024 });
            services.AddAuthentication(options =>
            {
                options.DefaultScheme = "Test";
                options.DefaultAuthenticateScheme = "Test";
                options.DefaultChallengeScheme = "Test";
            }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_artifactRoot))
            Directory.Delete(_artifactRoot, recursive: true);
    }
}

public sealed class TestAuthenticationHandler(
  IOptionsMonitor<AuthenticationSchemeOptions> options,
  ILoggerFactory logger,
  UrlEncoder encoder)
  : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var subject = Request.Headers["X-Test-Subject"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(subject))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", subject) };
        var tenantId = Request.Headers["X-Test-Tenant"].FirstOrDefault();
        if (Guid.TryParse(tenantId, out var parsedTenantId))
            claims.Add(new Claim("tenant_id", parsedTenantId.ToString()));
        claims.AddRange(Request.Headers["X-Test-Roles"]
            .SelectMany(value => (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(role => new Claim("role", role)));
        var identity = new ClaimsIdentity(claims, Scheme.Name, "sub", "role");
        var principal = new ClaimsPrincipal(identity);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
