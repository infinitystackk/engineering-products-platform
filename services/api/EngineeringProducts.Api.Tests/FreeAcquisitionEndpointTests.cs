using System.Net;
using System.Net.Http.Json;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Products.Domain;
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
}
