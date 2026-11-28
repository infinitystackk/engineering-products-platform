using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Products.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class FreeAcquisitionEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public FreeAcquisitionEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Acquisition_requires_authentication()
    {
        var slug = await SeedPublishedProductAsync("free");
        var response = await _client.PostAsync($"/api/marketplace/products/{slug}/acquire", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Free_acquisition_is_idempotent_and_creates_one_release_entitlement()
    {
        var slug = await SeedPublishedProductAsync("free");
        using var firstRequest = AuthenticatedRequest(HttpMethod.Post, $"/api/marketplace/products/{slug}/acquire", "buyer-a");
        var first = await _client.SendAsync(firstRequest);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstPayload = await first.Content.ReadFromJsonAsync<AcquisitionPayload>();
        Assert.NotNull(firstPayload);
        Assert.False(firstPayload.AlreadyAcquired);

        using var secondRequest = AuthenticatedRequest(HttpMethod.Post, $"/api/marketplace/products/{slug}/acquire", "buyer-a");
        var second = await _client.SendAsync(secondRequest);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondPayload = await second.Content.ReadFromJsonAsync<AcquisitionPayload>();
        Assert.NotNull(secondPayload);
        Assert.True(secondPayload.AlreadyAcquired);
        Assert.Equal(firstPayload.EntitlementId, secondPayload.EntitlementId);
        Assert.Equal(firstPayload.ProductReleaseId, secondPayload.ProductReleaseId);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await db.ProductEntitlements.CountAsync(x => x.BuyerSubjectId == "buyer-a"));
    }

    [Fact]
    public async Task Authenticated_buyer_can_report_a_listing_once_and_report_is_audited()
    {
        var slug = await SeedPublishedProductAsync("free");
        using var request = AuthenticatedRequest(HttpMethod.Post, $"/api/marketplace/products/{slug}/reports", "reporting-buyer");
        request.Content = JsonContent.Create(new { category = "security", details = "Package appears to contain an exposed credential." });
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var duplicate = AuthenticatedRequest(HttpMethod.Post, $"/api/marketplace/products/{slug}/reports", "reporting-buyer");
        duplicate.Content = JsonContent.Create(new { category = "security", details = "Second pending report." });
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(duplicate)).StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var report = await db.MarketplaceListingReports.SingleAsync(x => x.ReporterSubjectId == "reporting-buyer");
        Assert.Equal("pending", report.Status);
        Assert.Equal("security", report.Category);
        Assert.Contains(db.AuditEvents, x => x.Action == "marketplace.listing-reported" && x.Target == report.ProductId.ToString("N"));
    }

    [Fact]
    public async Task Paid_listing_is_not_visible_or_acquirable_in_free_only_mvp()
    {
        var slug = await SeedPublishedProductAsync("one-time", 25m);

        var catalogue = await _client.GetAsync($"/api/catalogue/products/{slug}");
        Assert.Equal(HttpStatusCode.NotFound, catalogue.StatusCode);

        using var request = AuthenticatedRequest(HttpMethod.Post, $"/api/marketplace/products/{slug}/acquire", "buyer-paid-test");
        var acquisition = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, acquisition.StatusCode);
    }

    [Fact]
    public async Task Public_listing_detail_exposes_buyer_decision_metadata()
    {
        var slug = await SeedPublishedProductAsync("free");
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var productId = await db.Products.Where(p => p.Slug == slug).Select(p => p.Id).SingleAsync();
            var listing = await db.CatalogueListings.SingleAsync(x => x.ProductId == productId);
            listing.PrerequisitesJson = System.Text.Json.JsonSerializer.Serialize(new[] { "Docker Desktop" });
            listing.CompatibilityJson = System.Text.Json.JsonSerializer.Serialize(new[] { "Kubernetes 1.30+" });
            listing.EvidenceUrlsJson = System.Text.Json.JsonSerializer.Serialize(new[] { "https://example.test/evidence" });
            listing.RequiredPermissionsJson = System.Text.Json.JsonSerializer.Serialize(new[] { "Cluster admin" });
            listing.ThirdPartyDependenciesJson = System.Text.Json.JsonSerializer.Serialize(new[] { "Helm" });
            listing.DeliverablesJson = System.Text.Json.JsonSerializer.Serialize(new[] { "Helm chart" });
            listing.ExclusionsJson = System.Text.Json.JsonSerializer.Serialize(new[] { "Cloud hosting" });
            listing.SupportPolicy = "Community support";
            listing.TestScope = "Unit and integration tests";
            listing.RequiredCosts = "None";
            listing.RollbackSteps = "Restore previous release";
            listing.RiskClassification = "configuration-changing";
            listing.SellerRightsConfirmed = true;
            listing.ContentSafetyConfirmed = true;
            await db.SaveChangesAsync();
        }

        var response = await _client.GetAsync($"/api/catalogue/products/{slug}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("Docker Desktop", root.GetProperty("prerequisites")[0].GetString());
        Assert.Equal("Kubernetes 1.30+", root.GetProperty("compatibility")[0].GetString());
        Assert.Equal("https://example.test/evidence", root.GetProperty("evidenceUrls")[0].GetString());
        Assert.Equal("Community support", root.GetProperty("supportPolicy").GetString());
        Assert.Equal("Unit and integration tests", root.GetProperty("testScope").GetString());
        Assert.Equal("None", root.GetProperty("requiredCosts").GetString());
        Assert.Equal("Restore previous release", root.GetProperty("rollbackSteps").GetString());
        Assert.Equal("configuration-changing", root.GetProperty("riskClassification").GetString());
        Assert.True(root.GetProperty("sellerRightsConfirmed").GetBoolean());
        Assert.True(root.GetProperty("contentSafetyConfirmed").GetBoolean());
        Assert.Equal(new string('a', 64), root.GetProperty("artifactSha256").GetString());
        Assert.Equal("published", root.GetProperty("packageValidationStatus").GetString());
        Assert.Equal("not-run", root.GetProperty("securityScanStatus").GetString());
    }

    [Fact]
    public async Task Buyer_library_is_scoped_to_authenticated_subject()
    {
        var slug = await SeedPublishedProductAsync("free");
        using var acquire = AuthenticatedRequest(HttpMethod.Post, $"/api/marketplace/products/{slug}/acquire", "buyer-library-a");
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(acquire)).StatusCode);

        using var otherBuyerRequest = AuthenticatedRequest(HttpMethod.Get, "/api/marketplace/library", "buyer-library-b");
        var otherBuyer = await _client.SendAsync(otherBuyerRequest);
        Assert.Equal(HttpStatusCode.OK, otherBuyer.StatusCode);
        Assert.Empty((await otherBuyer.Content.ReadFromJsonAsync<List<LibraryPayload>>())!);

        using var ownerRequest = AuthenticatedRequest(HttpMethod.Get, "/api/marketplace/library", "buyer-library-a");
        var owner = await _client.SendAsync(ownerRequest);
        Assert.Equal(HttpStatusCode.OK, owner.StatusCode);
        Assert.Single((await owner.Content.ReadFromJsonAsync<List<LibraryPayload>>())!);
    }


    [Fact]
    public async Task Download_requires_an_active_entitlement_for_the_exact_release()
    {
        var slug = await SeedPublishedProductAsync("free");
        Guid releaseId;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            releaseId = await db.ProductReleases
                .Where(x => x.Product.Slug == slug)
                .Select(x => x.Id)
                .SingleAsync();
        }

        using var deniedRequest = AuthenticatedRequest(
            HttpMethod.Get, $"/api/marketplace/releases/{releaseId}/download", "buyer-without-entitlement");
        var denied = await _client.SendAsync(deniedRequest);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);

        using var acquireRequest = AuthenticatedRequest(
            HttpMethod.Post, $"/api/marketplace/products/{slug}/acquire", "buyer-download-owner");
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(acquireRequest)).StatusCode);

        var storage = _factory.Services.GetRequiredService<ProductArtifactStorageOptions>();
        var publishedDirectory = Path.Combine(storage.RootPath, "published");
        Directory.CreateDirectory(publishedDirectory);
        var expectedBytes = System.Text.Encoding.UTF8.GetBytes("private-release-test-bytes");
        await File.WriteAllBytesAsync(Path.Combine(publishedDirectory, $"{releaseId:N}.zip"), expectedBytes);

        using var ownerRequest = AuthenticatedRequest(
            HttpMethod.Get, $"/api/marketplace/releases/{releaseId}/download", "buyer-download-owner");
        var allowed = await _client.SendAsync(ownerRequest);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(expectedBytes, await allowed.Content.ReadAsByteArrayAsync());
        Assert.Equal("private, no-store", allowed.Headers.CacheControl?.ToString());

        using var ownerHistoryRequest = AuthenticatedRequest(HttpMethod.Get, "/api/marketplace/download-history", "buyer-download-owner");
        var ownerHistory = await _client.SendAsync(ownerHistoryRequest);
        Assert.Equal(HttpStatusCode.OK, ownerHistory.StatusCode);
        var ownerEvents = await ownerHistory.Content.ReadFromJsonAsync<List<DownloadHistoryPayload>>();
        Assert.Single(ownerEvents!);
        Assert.Equal("succeeded", ownerEvents[0].Outcome);

        using var deniedHistoryRequest = AuthenticatedRequest(HttpMethod.Get, "/api/marketplace/download-history", "buyer-without-entitlement");
        var deniedHistory = await _client.SendAsync(deniedHistoryRequest);
        var deniedEvents = await deniedHistory.Content.ReadFromJsonAsync<List<DownloadHistoryPayload>>();
        Assert.Single(deniedEvents!);
        Assert.Equal("denied", deniedEvents[0].Outcome);
    }

    [Fact]
    public async Task Revoked_entitlement_and_hidden_listing_block_downloads()
    {
        var slug = await SeedPublishedProductAsync("free");
        using var acquire = AuthenticatedRequest(HttpMethod.Post, "/api/marketplace/products/" + slug + "/acquire", "buyer-revocation-test");
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(acquire)).StatusCode);

        Guid releaseId;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var productId = await db.Products.Where(x => x.Slug == slug).Select(x => x.Id).SingleAsync();
            releaseId = await db.ProductReleases.Where(x => x.ProductId == productId).Select(x => x.Id).SingleAsync();
            var entitlement = await db.ProductEntitlements.SingleAsync(x => x.BuyerSubjectId == "buyer-revocation-test" && x.ProductReleaseId == releaseId);
            entitlement.Status = "revoked";
            await db.SaveChangesAsync();
        }

        using var revokedRequest = AuthenticatedRequest(HttpMethod.Get, "/api/marketplace/releases/" + releaseId + "/download", "buyer-revocation-test");
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(revokedRequest)).StatusCode);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var productId = await db.Products.Where(x => x.Slug == slug).Select(x => x.Id).SingleAsync();
            var entitlement = await db.ProductEntitlements.SingleAsync(x => x.BuyerSubjectId == "buyer-revocation-test" && x.ProductReleaseId == releaseId);
            entitlement.Status = "active";
            var listing = await db.CatalogueListings.SingleAsync(x => x.ProductId == productId);
            listing.IsPublished = false;
            await db.SaveChangesAsync();
        }

        using var hiddenRequest = AuthenticatedRequest(HttpMethod.Get, "/api/marketplace/releases/" + releaseId + "/download", "buyer-revocation-test");
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(hiddenRequest)).StatusCode);
    }

    private async Task<string> SeedPublishedProductAsync(string pricingModel, decimal? priceAmount = null)
    {
        var now = DateTimeOffset.UtcNow;
        var productId = Guid.NewGuid();
        var slug = $"marketplace-{Guid.NewGuid():N}";
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Products.Add(new ProductRecord
        {
            Id = productId,
            Slug = slug,
            Name = "Marketplace integration test product",
            Description = "A test listing for free acquisition.",
            LifecycleStatus = "published",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        db.ProductReleases.Add(new ProductRelease
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            Version = "1.0.0",
            ManifestJson = "{}",
            ArtifactSha256 = new string('a', 64),
            Status = "published",
            ArtifactStorageKey = "published/test.zip",
            CreatedAtUtc = now,
            PublishedAtUtc = now
        });
        db.CatalogueListings.Add(new CatalogueListing
        {
            Id = Guid.NewGuid(),
            ProductId = productId,
            Category = "test",
            Summary = "Test listing",
            IsPublished = true,
            ListingType = "official",
            SubmissionStatus = "approved",
            PricingModel = pricingModel,
            PriceAmount = priceAmount,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();
        return slug;
    }

    private static HttpRequestMessage AuthenticatedRequest(HttpMethod method, string path, string subject)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Test-Subject", subject);
        return request;
    }

    private sealed record AcquisitionPayload(
        Guid EntitlementId, Guid ProductReleaseId, string Slug, string ProductName,
        string Version, DateTimeOffset AcquiredAtUtc, string Status, bool AlreadyAcquired);

    private sealed record LibraryPayload(
        Guid EntitlementId, Guid ProductReleaseId, string Slug, string ProductName,
        string Version, DateTimeOffset AcquiredAtUtc, string Status);

    private sealed record DownloadHistoryPayload(
        Guid Id, Guid ProductReleaseId, string Slug, string ProductName,
        string Version, string Outcome, DateTimeOffset OccurredAtUtc);
}
