using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Catalogue.Contracts;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Api;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Workspaces.Api;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class ApiEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public ApiEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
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
                PriceMinorUnits = 1299,
                Currency = "USD",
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
        Assert.Equal(1299, result.PriceMinorUnits);
        Assert.Equal("USD", result.Currency);

        var detail = await _client.GetFromJsonAsync<CatalogueProductResponse>($"/api/catalogue/products/{slug}");
        Assert.NotNull(detail);
        Assert.Equal("1.1.0", detail.Version);
        Assert.Equal(1299, detail.PriceMinorUnits);
        Assert.Equal("USD", detail.Currency);
        Assert.Equal(new string('b', 64), detail.ArtifactSha256);

        var search = await _client.GetFromJsonAsync<CatalogueProductSearchResponse>(
            $"/api/catalogue/products/search?q=integration&category={category}&currency=USD&sort=price-low&page=1&pageSize=1");
        Assert.NotNull(search);
        Assert.Equal(1, search.TotalCount);
        Assert.Equal(1, search.TotalPages);
        Assert.Equal(slug, Assert.Single(search.Items).Slug);
        var categories = await _client.GetFromJsonAsync<List<string>>("/api/catalogue/products/categories");
        Assert.Contains(category, categories!);
    }

    [Fact]
    public async Task Catalogue_search_rejects_invalid_pagination_and_currency_sort_without_currency()
    {
        var response = await _client.GetAsync("/api/catalogue/products/search?page=0&pageSize=49&sort=price-low");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Catalogue_detail_returns_not_found_for_unknown_slug()
    {
        var response = await _client.GetAsync("/api/catalogue/products/not-a-real-product");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Catalogue_does_not_expose_quarantined_releases_even_when_listing_is_published()
    {
        var now = DateTimeOffset.UtcNow;
        var productId = Guid.NewGuid();
        var slug = $"quarantined-{Guid.NewGuid():N}";
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.Products.Add(new ProductRecord
            {
                Id = productId, Slug = slug, Name = "Quarantined package", Description = "Never public.",
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
            db.ProductReleases.Add(new ProductRelease
            {
                Id = Guid.NewGuid(), ProductId = productId, Version = "1.0.0", ManifestJson = "{}",
                ArtifactSha256 = new string('c', 64), Status = "quarantined", CreatedAtUtc = now, PublishedAtUtc = now
            });
            db.CatalogueListings.Add(new CatalogueListing
            {
                Id = Guid.NewGuid(), ProductId = productId, Category = "internal", Summary = "Unapproved",
                IsPublished = true, SortOrder = 0, CreatedAtUtc = now, UpdatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/catalogue/products/{slug}")).StatusCode);
        var list = await _client.GetFromJsonAsync<List<CatalogueProductResponse>>("/api/catalogue/products?category=internal");
        Assert.DoesNotContain(list!, product => product.Slug == slug);
    }

    [Fact]
    public async Task Catalogue_database_constraints_reject_invalid_prices_and_currency_codes()
    {
        foreach (var item in new[] { (Price: -1, Currency: "USD"), (Price: 100, Currency: "usd") })
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.CatalogueListings.Add(new CatalogueListing
            {
                Id = Guid.NewGuid(), ProductId = Guid.NewGuid(), Category = "test", Summary = "constraint test",
                PriceMinorUnits = item.Price, Currency = item.Currency, IsPublished = false,
                SortOrder = 0, CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Readiness_is_healthy_when_postgres_is_reachable()
    {
        var response = await _client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Identity_registration_creates_tenant_scoped_admin_and_http_only_session()
    {
        var email = $"identity-{Guid.NewGuid():N}@example.test";
        var registration = new
        {
            email,
            password = "Correct-Horse7!Battery",
            displayName = "Identity Test",
            tenantName = "Identity Test Workspace"
        };
        var response = await _client.PostAsJsonAsync("/api/identity/register", registration);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), value =>
            value.StartsWith("engineering_platform_session=", StringComparison.Ordinal) &&
            value.Contains("httponly", StringComparison.OrdinalIgnoreCase) &&
            value.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase));
        var payload = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(payload);
        Assert.Equal(email, payload.User.Email);
        Assert.Equal("tenant-admin", payload.User.TenantRole);
        var cookie = response.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];
        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/identity/me");
        meRequest.Headers.Add("Cookie", cookie);
        var meResponse = await _client.SendAsync(meRequest);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        using var tenantRequest = new HttpRequestMessage(HttpMethod.Get, "/api/identity/tenant");
        tenantRequest.Headers.Add("Cookie", cookie);
        var tenantResponse = await _client.SendAsync(tenantRequest);
        Assert.Equal(HttpStatusCode.OK, tenantResponse.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Contains(db.AuditEvents, audit => audit.Action == "account.registered" && audit.ActorUserId == payload.User.UserId);
    }

    [Fact]
    public async Task Identity_protects_account_and_tenant_routes_and_rejects_weak_passwords()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/identity/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/identity/tenant")).StatusCode);

        var response = await _client.PostAsJsonAsync("/api/identity/register", new
        {
            email = $"weak-{Guid.NewGuid():N}@example.test",
            password = "password",
            displayName = "Weak Password Test",
            tenantName = "Weak Password Workspace"
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Identity_login_uses_a_generic_failure_and_returns_a_fresh_session_on_success()
    {
        var email = $"login-{Guid.NewGuid():N}@example.test";
        var password = "Correct-Horse7!Battery";
        var registration = await _client.PostAsJsonAsync("/api/identity/register", new
        {
            email, password, displayName = "Login Test", tenantName = "Login Test Workspace"
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);

        var wrongPassword = await _client.PostAsJsonAsync("/api/identity/login", new { email, password = "incorrect" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        var missingAccount = await _client.PostAsJsonAsync("/api/identity/login", new { email = "missing@example.test", password });
        Assert.Equal(wrongPassword.StatusCode, missingAccount.StatusCode);

        var login = await _client.PostAsJsonAsync("/api/identity/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("engineering_platform_session=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Local_password_registration_and_login_are_disabled_outside_development()
    {
        using var productionFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Authentication:Jwt:SigningKey", "test-only-signing-secret-at-least-32-bytes-long");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Authentication:Jwt:SigningKey"] = "test-only-signing-secret-at-least-32-bytes-long"
                }));
        });
        using var productionClient = productionFactory.CreateClient();

        var response = await productionClient.PostAsJsonAsync("/api/identity/login", new { email = "user@example.test", password = "not-used" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Workspace_projects_and_environments_are_persisted_and_tenant_scoped()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/workspaces/projects")).StatusCode);
        var firstCookie = await RegisterAndGetCookieAsync($"workspace-{Guid.NewGuid():N}@example.test");
        var secondCookie = await RegisterAndGetCookieAsync($"workspace-{Guid.NewGuid():N}@example.test");

        using var createProjectRequest = JsonRequest(HttpMethod.Post, "/api/workspaces/projects", firstCookie,
            new { name = "Payments API", slug = "payments-api", description = "Core payments service" });
        using var createProjectResponse = await _client.SendAsync(createProjectRequest);
        Assert.Equal(HttpStatusCode.Created, createProjectResponse.StatusCode);
        var project = await createProjectResponse.Content.ReadFromJsonAsync<ProjectResponse>();
        Assert.NotNull(project);
        Assert.Equal("payments-api", project.Slug);

        using var createEnvironmentRequest = JsonRequest(HttpMethod.Post, $"/api/workspaces/projects/{project.Id}/environments", firstCookie,
            new { name = "Production EU", tier = "production" });
        using var createEnvironmentResponse = await _client.SendAsync(createEnvironmentRequest);
        Assert.Equal(HttpStatusCode.Created, createEnvironmentResponse.StatusCode);
        var environment = await createEnvironmentResponse.Content.ReadFromJsonAsync<EnvironmentResponse>();
        Assert.NotNull(environment);
        Assert.Equal("production-eu", environment.Slug);

        using var updateEnvironmentRequest = JsonRequest(HttpMethod.Put, $"/api/workspaces/projects/{project.Id}/environments/{environment.Id}", firstCookie,
            new { name = "Production EU Primary", tier = "production" });
        using var updateEnvironmentResponse = await _client.SendAsync(updateEnvironmentRequest);
        Assert.Equal(HttpStatusCode.OK, updateEnvironmentResponse.StatusCode);
        environment = await updateEnvironmentResponse.Content.ReadFromJsonAsync<EnvironmentResponse>();
        Assert.Equal("production-eu-primary", environment!.Slug);

        using var ownProjectRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/workspaces/projects/{project.Id}");
        ownProjectRequest.Headers.Add("Cookie", firstCookie);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(ownProjectRequest)).StatusCode);

        using var otherTenantRead = new HttpRequestMessage(HttpMethod.Get, $"/api/workspaces/projects/{project.Id}");
        otherTenantRead.Headers.Add("Cookie", secondCookie);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(otherTenantRead)).StatusCode);

        using var otherTenantEnvironment = JsonRequest(HttpMethod.Post, $"/api/workspaces/projects/{project.Id}/environments", secondCookie,
            new { name = "Staging", tier = "staging" });
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(otherTenantEnvironment)).StatusCode);

        using var archiveEnvironment = new HttpRequestMessage(HttpMethod.Post, $"/api/workspaces/projects/{project.Id}/environments/{environment.Id}/archive");
        archiveEnvironment.Headers.Add("Cookie", firstCookie);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(archiveEnvironment)).StatusCode);
        using var listEnvironments = new HttpRequestMessage(HttpMethod.Get, $"/api/workspaces/projects/{project.Id}/environments");
        listEnvironments.Headers.Add("Cookie", firstCookie);
        var environments = await (await _client.SendAsync(listEnvironments)).Content.ReadFromJsonAsync<List<EnvironmentResponse>>();
        Assert.Empty(environments!);
    }

    private async Task<string> RegisterAndGetCookieAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/identity/register", new
        {
            email,
            password = "Correct-Horse7!Battery",
            displayName = "Workspace Test",
            tenantName = "Workspace Test Tenant"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return response.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];
    }

    private static HttpRequestMessage JsonRequest(HttpMethod method, string path, string cookie, object body)
    {
        var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("Cookie", cookie);
        return request;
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
          "resourceTypes": ["network"]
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
