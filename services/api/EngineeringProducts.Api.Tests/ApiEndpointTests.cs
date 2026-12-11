using System.Net;
using System.Net.Http.Json;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using EngineeringProducts.Api.Catalogue.Contracts;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Commerce.Api;
using EngineeringProducts.Api.Commerce.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Api;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Api;
using EngineeringProducts.Api.Products.Application;
using EngineeringProducts.Api.Workspaces.Api;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
    public async Task Product_factory_approval_requires_a_tenant_admin_session()
    {
        var response = await _client.PostAsync($"/api/product-factory/drafts/{Guid.NewGuid()}/submit-for-approval", content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Commerce_checkout_and_download_fail_closed_outside_development()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Authentication:Jwt:SigningKey", "test-only-signing-secret-at-least-32-bytes-long");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Authentication:Jwt:SigningKey"] = "test-only-signing-secret-at-least-32-bytes-long"
                }));
        });
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable,
            (await client.PostAsync("/api/commerce/purchases/sample-cloud-foundation", content: null)).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable,
            (await client.GetAsync("/api/commerce/downloads/sample-cloud-foundation")).StatusCode);
    }

    [Fact]
    public async Task Development_checkout_is_simulated_tenant_scoped_and_download_checks_integrity()
    {
        var root = Path.Combine(Path.GetTempPath(), "epp-commerce-tests", Guid.NewGuid().ToString("N"));
        var deliveryRoot = Path.Combine(root, "delivery-products");
        var relativeArtifact = "delivery-products/commerce-test.zip";
        var artifactPath = Path.Combine(deliveryRoot, "commerce-test.zip");
        Directory.CreateDirectory(deliveryRoot);
        await using (var stream = new FileStream(artifactPath, FileMode.CreateNew, FileAccess.Write))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        await using (var entry = archive.CreateEntry("README.md").Open())
            await entry.WriteAsync(System.Text.Encoding.UTF8.GetBytes("Safe test package\n"));

        await using var hashStream = File.OpenRead(artifactPath);
        var artifactHash = Convert.ToHexString(await SHA256.HashDataAsync(hashStream)).ToLowerInvariant();
        var productId = Guid.NewGuid();
        var releaseId = Guid.NewGuid();
        var slug = $"commerce-test-{Guid.NewGuid():N}";
        var now = DateTimeOffset.UtcNow;
        Guid userId = Guid.Empty;
        Guid tenantId = Guid.Empty;
        Guid otherUserId = Guid.Empty;
        Guid otherTenantId = Guid.Empty;

        var concurrentPurchase = new ConcurrentEntitlementInsert();
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ProductRegistry:ArtifactsPath"] = root,
                    ["ProductRegistry:DeliveryArtifactsPath"] = deliveryRoot
                }));
            builder.ConfigureTestServices(services => services.ConfigureDbContext<PlatformDbContext>(
                options => options.AddInterceptors(concurrentPurchase)));
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        try
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                db.Products.Add(new ProductRecord
                {
                    Id = productId, Slug = slug, Name = "Commerce test package", Description = "API integration test.",
                    CreatedAtUtc = now, UpdatedAtUtc = now
                });
                db.ProductReleases.Add(new ProductRelease
                {
                    Id = releaseId, ProductId = productId, Version = "1.0.0", ManifestJson = "{}",
                    ArtifactSha256 = artifactHash, ArtifactRelativePath = relativeArtifact, Status = "published",
                    CreatedAtUtc = now, PublishedAtUtc = now
                });
                db.CatalogueListings.Add(new CatalogueListing
                {
                    Id = Guid.NewGuid(), ProductId = productId, Category = "tests", Summary = "Commerce test package",
                    PriceMinorUnits = 1299, Currency = "USD", IsPublished = true, SortOrder = 1,
                    CreatedAtUtc = now, UpdatedAtUtc = now
                });
                await db.SaveChangesAsync();
            }

            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.PostAsync($"/api/commerce/purchases/{slug}", content: null)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.GetAsync($"/api/commerce/downloads/{slug}")).StatusCode);

            var email = $"commerce-{Guid.NewGuid():N}@example.test";
            var registration = await client.PostAsJsonAsync("/api/identity/register", new
            {
                email, password = "Correct-Horse7!Battery", displayName = "Commerce Test", tenantName = "Commerce Test Workspace"
            });
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
            var session = await registration.Content.ReadFromJsonAsync<SessionResponse>();
            userId = session!.User.UserId;
            tenantId = session.User.TenantId;
            var cookie = registration.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];

            using var purchaseRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/commerce/purchases/{slug}");
            using var concurrentRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/commerce/purchases/{slug}");
            purchaseRequest.Headers.Add("Cookie", cookie);
            concurrentRequest.Headers.Add("Cookie", cookie);
            var responses = await Task.WhenAll(client.SendAsync(purchaseRequest), client.SendAsync(concurrentRequest));
            using var purchaseResponse = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            using var conflictResponse = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            using var purchaseJson = System.Text.Json.JsonDocument.Parse(await purchaseResponse.Content.ReadAsStringAsync());
            Assert.Equal("simulation-only", purchaseJson.RootElement.GetProperty("paymentStatus").GetString());
            Assert.True(purchaseJson.RootElement.GetProperty("isSimulation").GetBoolean());

            using var duplicatePurchase = new HttpRequestMessage(HttpMethod.Post, $"/api/commerce/purchases/{slug}");
            duplicatePurchase.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(duplicatePurchase)).StatusCode);

            using var historyRequest = new HttpRequestMessage(HttpMethod.Get, "/api/commerce/purchases");
            historyRequest.Headers.Add("Cookie", cookie);
            var history = await (await client.SendAsync(historyRequest)).Content.ReadFromJsonAsync<List<PurchaseHistoryItem>>();
            var historyItem = Assert.Single(history!);
            Assert.True(historyItem.HasActiveEntitlement);
            Assert.Equal(1299, historyItem.PriceMinorUnits);
            using var purchaseDetailRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/commerce/purchases/{historyItem.PurchaseId}");
            purchaseDetailRequest.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(purchaseDetailRequest)).StatusCode);

            using var downloadRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/commerce/downloads/{slug}");
            downloadRequest.Headers.Add("Cookie", cookie);
            var downloadResponse = await client.SendAsync(downloadRequest);
            Assert.Equal(HttpStatusCode.OK, downloadResponse.StatusCode);
            Assert.Equal(await File.ReadAllBytesAsync(artifactPath), await downloadResponse.Content.ReadAsByteArrayAsync());

            await File.AppendAllTextAsync(artifactPath, "tampered");
            using var tamperedDownload = new HttpRequestMessage(HttpMethod.Get, $"/api/commerce/downloads/{slug}");
            tamperedDownload.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.SendAsync(tamperedDownload)).StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                await db.ProductReleases.Where(x => x.Id == releaseId).ExecuteUpdateAsync(update =>
                    update.SetProperty(x => x.Status, "pending-review"));
                await db.CatalogueListings.Where(x => x.ProductId == productId).ExecuteUpdateAsync(update =>
                    update.SetProperty(x => x.IsPublished, false));
            }
            using var unpublishedPurchase = new HttpRequestMessage(HttpMethod.Post, $"/api/commerce/purchases/{slug}");
            unpublishedPurchase.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(unpublishedPurchase)).StatusCode);
            using var unpublishedDownload = new HttpRequestMessage(HttpMethod.Get, $"/api/commerce/downloads/{slug}");
            unpublishedDownload.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(unpublishedDownload)).StatusCode);

            var otherRegistration = await client.PostAsJsonAsync("/api/identity/register", new
            {
                email = $"other-commerce-{Guid.NewGuid():N}@example.test", password = "Correct-Horse7!Battery",
                displayName = "Other Commerce Test", tenantName = "Other Commerce Test Workspace"
            });
            Assert.Equal(HttpStatusCode.Created, otherRegistration.StatusCode);
            var otherSession = await otherRegistration.Content.ReadFromJsonAsync<SessionResponse>();
            otherUserId = otherSession!.User.UserId;
            otherTenantId = otherSession.User.TenantId;
            var otherCookie = otherRegistration.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];
            using var otherPurchaseRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/commerce/purchases/{historyItem.PurchaseId}");
            otherPurchaseRequest.Headers.Add("Cookie", otherCookie);
            Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(otherPurchaseRequest)).StatusCode);
            using var otherTenantDownload = new HttpRequestMessage(HttpMethod.Get, $"/api/commerce/downloads/{slug}");
            otherTenantDownload.Headers.Add("Cookie", otherCookie);
            Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(otherTenantDownload)).StatusCode);
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            await db.CommerceEntitlements.Where(x => x.ProductReleaseId == releaseId).ExecuteDeleteAsync();
            await db.CommercePurchases.Where(x => x.ProductReleaseId == releaseId).ExecuteDeleteAsync();
            if (userId != Guid.Empty)
            {
                await db.AuditEvents.Where(x => x.ActorUserId == userId || x.TenantId == tenantId).ExecuteDeleteAsync();
                await db.Users.Where(x => x.Id == userId).ExecuteDeleteAsync();
                await db.Tenants.Where(x => x.Id == tenantId).ExecuteDeleteAsync();
            }
            if (otherUserId != Guid.Empty)
            {
                await db.AuditEvents.Where(x => x.ActorUserId == otherUserId || x.TenantId == otherTenantId).ExecuteDeleteAsync();
                await db.Users.Where(x => x.Id == otherUserId).ExecuteDeleteAsync();
                await db.Tenants.Where(x => x.Id == otherTenantId).ExecuteDeleteAsync();
            }
            await db.CatalogueListings.Where(x => x.ProductId == productId).ExecuteDeleteAsync();
            await db.ProductReleases.Where(x => x.Id == releaseId).ExecuteDeleteAsync();
            await db.Products.Where(x => x.Id == productId).ExecuteDeleteAsync();
            Directory.Delete(root, recursive: true);
        }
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

        try
        {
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
        finally
        {
            await RemoveCatalogueTestProductAsync(productId);
        }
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

        try
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/catalogue/products/{slug}")).StatusCode);
            var list = await _client.GetFromJsonAsync<List<CatalogueProductResponse>>("/api/catalogue/products?category=internal");
            Assert.DoesNotContain(list!, product => product.Slug == slug);
        }
        finally
        {
            await RemoveCatalogueTestProductAsync(productId);
        }
    }

    private async Task RemoveCatalogueTestProductAsync(Guid productId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.CommerceEntitlements.Where(e => db.CommercePurchases.Any(p => p.Id == e.PurchaseId && p.ProductId == productId)).ExecuteDeleteAsync();
        await db.CommercePurchases.Where(x => x.ProductId == productId).ExecuteDeleteAsync();
        await db.CatalogueListings.Where(x => x.ProductId == productId).ExecuteDeleteAsync();
        await db.ProductReleases.Where(x => x.ProductId == productId).ExecuteDeleteAsync();
        await db.Products.Where(x => x.Id == productId).ExecuteDeleteAsync();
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
        Assert.Equal(HttpStatusCode.ServiceUnavailable,
            (await productionClient.GetAsync("/api/identity/oidc/login")).StatusCode);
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

    [Fact]
    public async Task Marketplace_review_requires_allowlisted_reviewer_and_blocks_approval_without_scan()
    {
        var productId = Guid.NewGuid();
        var releaseId = Guid.NewGuid();
        var slug = $"review-test-{Guid.NewGuid():N}";
        var now = DateTimeOffset.UtcNow;
        var artifactRoot = Path.Combine(Path.GetTempPath(), "epp-review-artifacts", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(artifactRoot);
        var artifactPath = Path.Combine(artifactRoot, "review-test.zip");
        await File.WriteAllTextAsync(artifactPath, "isolated review integration package");
        var artifactSha256 = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(artifactPath))).ToLowerInvariant();
        Guid userId = Guid.Empty;
        Guid tenantId = Guid.Empty;
        using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ProductRegistry:DeliveryArtifactsPath"] = artifactRoot,
                    ["ProductRegistry:ValidatedArtifactsPath"] = Path.Combine(artifactRoot, "validated")
                })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/marketplace/reviews")).StatusCode);

        try
        {
            var registration = await client.PostAsJsonAsync("/api/identity/register", new
            {
                email = $"review-{Guid.NewGuid():N}@example.test", password = "Correct-Horse7!Battery",
                displayName = "Review Test", tenantName = "Review Test Workspace"
            });
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
            var session = await registration.Content.ReadFromJsonAsync<SessionResponse>();
            userId = session!.User.UserId;
            tenantId = session.User.TenantId;
            var cookie = registration.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];
            var configuration = factory.Services.GetRequiredService<IConfiguration>();
            configuration["Marketplace:ReviewerUserIds:0"] = userId.ToString();

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                db.Products.Add(new ProductRecord
                {
                    Id = productId, Slug = slug, Name = "Review test candidate", Description = "Review boundary test.",
                    CreatedAtUtc = now, UpdatedAtUtc = now, OwnerUserId = userId, OwnerTenantId = tenantId
                });
                db.ProductReleases.Add(new ProductRelease
                {
                    Id = releaseId, ProductId = productId, Version = "1.0.0",
                    ManifestJson = "{\"security\":{\"archiveValidation\":\"passed\",\"malwareScanStatus\":\"not-configured\"},\"testEvidence\":{\"status\":\"passed\"}}",
                    ArtifactSha256 = artifactSha256, ArtifactRelativePath = "delivery-products/review-test.zip",
                    Status = "pending-review", CreatedAtUtc = now
                });
                db.CatalogueListings.Add(new CatalogueListing
                {
                    Id = Guid.NewGuid(), ProductId = productId, Category = "tests", Summary = "Review boundary test",
                    PriceMinorUnits = 500, Currency = "USD", IsPublished = false, SortOrder = 1,
                    CreatedAtUtc = now, UpdatedAtUtc = now
                });
                await db.SaveChangesAsync();
            }

            using var selfReview = new HttpRequestMessage(HttpMethod.Post, $"/api/marketplace/reviews/{releaseId}/approve")
            {
                Content = JsonContent.Create(new ReviewCommentRequest("Attempted self-review"))
            };
            selfReview.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(selfReview)).StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                var product = await db.Products.SingleAsync(x => x.Id == productId);
                product.OwnerUserId = null;
                product.OwnerTenantId = null;
                await db.SaveChangesAsync();
            }

            using var queueRequest = new HttpRequestMessage(HttpMethod.Get, "/api/marketplace/reviews");
            queueRequest.Headers.Add("Cookie", cookie);
            var queueResponse = await client.SendAsync(queueRequest);
            Assert.Equal(HttpStatusCode.OK, queueResponse.StatusCode);
            var queue = await queueResponse.Content.ReadFromJsonAsync<List<ReviewQueueItem>>();
            Assert.Contains(queue!, item => item.ReleaseId == releaseId && item.MalwareScanStatus == "not-configured");

            using var approveRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/marketplace/reviews/{releaseId}/approve")
            {
                Content = JsonContent.Create(new ReviewCommentRequest("Looks good"))
            };
            approveRequest.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(approveRequest)).StatusCode);

            using var invalidRejectRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/marketplace/reviews/{releaseId}/reject")
            {
                Content = JsonContent.Create(new ReviewCommentRequest("  "))
            };
            invalidRejectRequest.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalidRejectRequest)).StatusCode);

            using var rejectRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/marketplace/reviews/{releaseId}/reject")
            {
                Content = JsonContent.Create(new ReviewCommentRequest("Provide a configured malware scan."))
            };
            rejectRequest.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(rejectRequest)).StatusCode);

            using var historyRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/marketplace/reviews/{releaseId}/history");
            historyRequest.Headers.Add("Cookie", cookie);
            var history = await (await client.SendAsync(historyRequest)).Content.ReadFromJsonAsync<List<ReviewDecisionResponse>>();
            var decision = Assert.Single(history!);
            Assert.Equal("rejected", decision.Action);
            Assert.Equal("Provide a configured malware scan.", decision.Comment);
            Assert.Equal(userId, decision.ReviewerUserId);

            var scanEvidence = new
            {
                scanner = "ClamAV",
                results = new[]
                {
                    new
                    {
                        status = "PASSED",
                        evidence = new
                        {
                            sha256 = artifactSha256,
                            sha256AfterScan = artifactSha256,
                            version = "ClamAV 1.5.5",
                            signatureDateUtc = now.AddDays(-1),
                            scanTimestampUtc = now
                        }
                    }
                }
            };
            var unboundManifest = JsonSerializer.Serialize(new
            {
                security = new { archiveValidation = "passed", malwareScanStatus = "passed", malwareScanEvidence =
                    new { scanner = "ClamAV", results = new[] { new { status = "PASSED", evidence = new
                    { sha256 = new string('b', 64), sha256AfterScan = new string('b', 64), version = "ClamAV 1.5.5",
                      signatureDateUtc = now.AddDays(-1), scanTimestampUtc = now } } } } },
                testEvidence = new { status = "passed" }
            });
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                await db.ProductReleases.Where(x => x.Id == releaseId).ExecuteUpdateAsync(update => update
                    .SetProperty(x => x.Status, "pending-review")
                    .SetProperty(x => x.ManifestJson, unboundManifest));
            }
            using var unboundApproval = new HttpRequestMessage(HttpMethod.Post, $"/api/marketplace/reviews/{releaseId}/approve")
            {
                Content = JsonContent.Create(new ReviewCommentRequest("Hash mismatch test"))
            };
            unboundApproval.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(unboundApproval)).StatusCode);

            var boundManifest = JsonSerializer.Serialize(new
            {
                security = new { archiveValidation = "passed", malwareScanStatus = "passed", malwareScanEvidence = scanEvidence },
                testEvidence = new { status = "passed" }
            });
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                await db.ProductReleases.Where(x => x.Id == releaseId)
                    .ExecuteUpdateAsync(update => update.SetProperty(x => x.ManifestJson, boundManifest));
            }
            using var boundApproval = new HttpRequestMessage(HttpMethod.Post, $"/api/marketplace/reviews/{releaseId}/approve")
            {
                Content = JsonContent.Create(new ReviewCommentRequest("Verified hash-bound scan"))
            };
            boundApproval.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(boundApproval)).StatusCode);

            using var publishRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/marketplace/releases/{releaseId}/publish");
            publishRequest.Headers.Add("Cookie", cookie);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(publishRequest)).StatusCode);
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            await db.ProductReviewDecisions.Where(x => x.ProductReleaseId == releaseId).ExecuteDeleteAsync();
            await db.AuditEvents.Where(x => x.ActorUserId == userId || x.TenantId == tenantId).ExecuteDeleteAsync();
            await db.CatalogueListings.Where(x => x.ProductId == productId).ExecuteDeleteAsync();
            await db.ProductReleases.Where(x => x.Id == releaseId).ExecuteDeleteAsync();
            await db.Products.Where(x => x.Id == productId).ExecuteDeleteAsync();
            if (userId != Guid.Empty)
            {
                await db.Users.Where(x => x.Id == userId).ExecuteDeleteAsync();
                await db.Tenants.Where(x => x.Id == tenantId).ExecuteDeleteAsync();
            }
            if (Directory.Exists(artifactRoot)) Directory.Delete(artifactRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Marketplace_owner_can_create_upload_and_submit_private_release_with_tenant_isolation()
    {
        var root = Path.Combine(Path.GetTempPath(), "epp-owner-upload-tests", Guid.NewGuid().ToString("N"));
        var slug = $"owner-product-{Guid.NewGuid():N}";
        var now = DateTimeOffset.UtcNow;
        Guid productId = Guid.Empty;
        Guid releaseId = Guid.Empty;
        Guid ownerId = Guid.Empty;
        Guid ownerTenantId = Guid.Empty;
        Guid otherUserId = Guid.Empty;
        Guid otherTenantId = Guid.Empty;
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ProductRegistry:UploadArtifactsPath"] = root }));
            builder.ConfigureTestServices(services => services.AddSingleton<IClamAvScanner, TestClamAvScanner>());
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        string ownerCookie = string.Empty;
        try
        {
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.GetAsync("/api/marketplace/owner/products")).StatusCode);
            var ownerRegistration = await client.PostAsJsonAsync("/api/identity/register", new
            {
                email = $"owner-{Guid.NewGuid():N}@example.test", password = "Correct-Horse7!Battery",
                displayName = "Product Owner", tenantName = "Owner Workspace"
            });
            Assert.Equal(HttpStatusCode.Created, ownerRegistration.StatusCode);
            var ownerSession = await ownerRegistration.Content.ReadFromJsonAsync<SessionResponse>();
            ownerId = ownerSession!.User.UserId;
            ownerTenantId = ownerSession.User.TenantId;
            ownerCookie = ownerRegistration.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];

            using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/marketplace/owner/products")
            {
                Content = JsonContent.Create(new ProductDraftRequest(slug, "Owner Product", "A tenant-owned test product.",
                    "devops", "An upload workflow integration test.", 500, "USD"))
            };
            createRequest.Headers.Add("Cookie", ownerCookie);
            var createResponse = await client.SendAsync(createRequest);
            Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
            var product = await createResponse.Content.ReadFromJsonAsync<OwnerProductResponse>();
            productId = product!.ProductId;
            Assert.Equal("draft", product.Status);

            byte[] zipBytes;
            await using (var stream = new MemoryStream())
            {
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
                await using (var entry = archive.CreateEntry("README.md").Open())
                    await entry.WriteAsync(System.Text.Encoding.UTF8.GetBytes("Owner-uploaded candidate package.\n"));
                zipBytes = stream.ToArray();
            }
            var sha256 = Convert.ToHexString(SHA256.HashData(zipBytes)).ToLowerInvariant();
            var manifest = JsonSerializer.Serialize(new ProductManifest("1.0", slug, "1.0.0", "Owner Product",
                "A tenant-owned test product.", "devops", "zip", "owner-product.zip", sha256));
            using var multipart = new MultipartFormDataContent();
            multipart.Add(new StringContent(manifest), "manifestJson");
            multipart.Add(new ByteArrayContent(zipBytes) { Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip") } },
                "package", "browser-supplied-name.zip");
            using var csrfRequest = new HttpRequestMessage(HttpMethod.Get, "/api/marketplace/owner/products/csrf-token");
            csrfRequest.Headers.Add("Cookie", ownerCookie);
            var csrfResponse = await client.SendAsync(csrfRequest);
            Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
            var csrf = await csrfResponse.Content.ReadFromJsonAsync<CsrfTokenResponse>();
            var csrfCookie = csrfResponse.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];
            using var uploadRequest = new HttpRequestMessage(HttpMethod.Post,
                $"/api/marketplace/owner/products/{productId}/releases") { Content = multipart };
            uploadRequest.Headers.Add("Cookie", $"{ownerCookie}; {csrfCookie}");
            uploadRequest.Headers.Add("X-CSRF-TOKEN", csrf!.RequestToken);
            var uploadResponse = await client.SendAsync(uploadRequest);
            Assert.True(uploadResponse.StatusCode == HttpStatusCode.Created,
                $"Upload returned {(int)uploadResponse.StatusCode}: {await uploadResponse.Content.ReadAsStringAsync()}");
            var uploaded = await uploadResponse.Content.ReadFromJsonAsync<UploadedReleaseResponse>();
            releaseId = uploaded!.ReleaseId;
            Assert.Equal("draft", uploaded.Status);
            Assert.Equal("passed", uploaded.MalwareScanStatus);
            Assert.Equal(sha256, uploaded.ArtifactSha256);

            using var submitRequest = new HttpRequestMessage(HttpMethod.Post,
                $"/api/marketplace/owner/products/{productId}/releases/{releaseId}/submit");
            submitRequest.Headers.Add("Cookie", ownerCookie);
            var submitResponse = await client.SendAsync(submitRequest);
            Assert.Equal(HttpStatusCode.OK, submitResponse.StatusCode);

            using var otherRegistration = await client.PostAsJsonAsync("/api/identity/register", new
            {
                email = $"other-owner-{Guid.NewGuid():N}@example.test", password = "Correct-Horse7!Battery",
                displayName = "Other Owner", tenantName = "Other Workspace"
            });
            Assert.Equal(HttpStatusCode.Created, otherRegistration.StatusCode);
            var otherSession = await otherRegistration.Content.ReadFromJsonAsync<SessionResponse>();
            otherUserId = otherSession!.User.UserId;
            otherTenantId = otherSession.User.TenantId;
            var otherCookie = otherRegistration.Headers.GetValues("Set-Cookie").Single().Split(';', 2)[0];
            using var crossTenantRequest = new HttpRequestMessage(HttpMethod.Get,
                $"/api/marketplace/owner/products/{productId}");
            crossTenantRequest.Headers.Add("Cookie", otherCookie);
            Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(crossTenantRequest)).StatusCode);

            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var storedProduct = await db.Products.SingleAsync(x => x.Id == productId);
            Assert.Equal(ownerTenantId, storedProduct.OwnerTenantId);
            Assert.Equal(ownerId, storedProduct.OwnerUserId);
            var storedRelease = await db.ProductReleases.SingleAsync(x => x.Id == releaseId);
            Assert.Equal("pending-review", storedRelease.Status);
            Assert.Equal(sha256, storedRelease.ArtifactSha256);
            Assert.StartsWith("owner-artifacts/", storedRelease.ArtifactRelativePath);
            Assert.True(File.Exists(Path.Combine(root, storedRelease.ArtifactRelativePath!.Replace('/', Path.DirectorySeparatorChar)["owner-artifacts/".Length..])));
            Assert.False(await db.CatalogueListings.Where(x => x.ProductId == productId).Select(x => x.IsPublished).SingleAsync());
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            if (releaseId != Guid.Empty)
                await db.ProductReleases.Where(x => x.Id == releaseId).ExecuteDeleteAsync();
            if (productId != Guid.Empty)
            {
                await db.CatalogueListings.Where(x => x.ProductId == productId).ExecuteDeleteAsync();
                await db.Products.Where(x => x.Id == productId).ExecuteDeleteAsync();
            }
            await db.AuditEvents.Where(x => x.ActorUserId == ownerId || x.ActorUserId == otherUserId ||
                x.TenantId == ownerTenantId || x.TenantId == otherTenantId).ExecuteDeleteAsync();
            if (ownerId != Guid.Empty) await db.Users.Where(x => x.Id == ownerId).ExecuteDeleteAsync();
            if (otherUserId != Guid.Empty) await db.Users.Where(x => x.Id == otherUserId).ExecuteDeleteAsync();
            if (ownerTenantId != Guid.Empty) await db.Tenants.Where(x => x.Id == ownerTenantId).ExecuteDeleteAsync();
            if (otherTenantId != Guid.Empty) await db.Tenants.Where(x => x.Id == otherTenantId).ExecuteDeleteAsync();
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private sealed record UploadedReleaseResponse(Guid ReleaseId, string Version, string Status,
        string ArtifactSha256, string ArchiveValidation, string MalwareScanStatus);
    private sealed class TestClamAvScanner : IClamAvScanner
    {
        public async Task<MalwareScanEvidence> ScanAsync(Stream package, CancellationToken cancellationToken)
        {
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(package, cancellationToken)).ToLowerInvariant();
            package.Position = 0;
            var now = DateTimeOffset.UtcNow;
            return new(MalwareScanStatus.Clean, hash, hash, "ClamAV 1.5.5", now.AddDays(-1), now, null);
        }
    }
    private sealed record CsrfTokenResponse(string RequestToken);

    private sealed record ServiceInfo(string Name, string Status);
    private sealed class ConcurrentEntitlementInsert : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothRequests = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _inserts;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<CommerceEntitlement>()
                .Any(entry => entry.State == EntityState.Added) == true)
            {
                if (Interlocked.Increment(ref _inserts) == 2)
                    _bothRequests.TrySetResult();
                await _bothRequests.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }

            return result;
        }
    }

}
