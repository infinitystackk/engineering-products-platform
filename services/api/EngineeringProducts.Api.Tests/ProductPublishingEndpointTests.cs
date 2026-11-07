using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Products.Application;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class ProductPublishingEndpointTests : IClassFixture<TestingWebApplicationFactory>
{
    private readonly TestingWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public ProductPublishingEndpointTests(TestingWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Draft_creation_requires_authenticated_vendor_role()
    {
        var anonymous = await _client.PostAsJsonAsync(
            "/api/product-factory/products", new CreateProductRequest("auth-test", "Auth test", "Test draft."));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var nonVendor = CreateRequest(
            HttpMethod.Post,
            "/api/product-factory/products",
            new CreateProductRequest("auth-test", "Auth test", "Test draft."),
            "user-without-vendor-role");
        var forbidden = await _client.SendAsync(nonVendor);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Product_owner_can_upload_one_version_but_other_vendors_cannot_and_versions_are_unique()
    {
        var draft = await CreateDraftAsync("vendor-a");
        var package = CreateZip();
        var manifest = CreateManifest(draft.Slug, "1.0.0", package);

        using var upload = CreateUploadRequest(draft.Id, manifest, package, "vendor-a");
        var uploaded = await _client.SendAsync(upload);
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var release = await uploaded.Content.ReadFromJsonAsync<ProductReleaseResponse>();
        Assert.NotNull(release);
        Assert.Equal("validated", release.Status);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant(), release.Sha256);

        using var duplicate = CreateUploadRequest(draft.Id, manifest, package, "vendor-a");
        var conflict = await _client.SendAsync(duplicate);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        using var otherVendor = CreateUploadRequest(draft.Id, manifest, package, "vendor-b");
        var hidden = await _client.SendAsync(otherVendor);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Fact]
    public async Task Malformed_zip_is_rejected_and_remains_unpublished_in_quarantine()
    {
        var draft = await CreateDraftAsync("vendor-malformed");
        var malformedZip = new byte[] { 0x13, 0x37, 0x00, 0xFF };
        var manifest = CreateManifest(draft.Slug, "1.0.0", malformedZip);

        using var upload = CreateUploadRequest(draft.Id, manifest, malformedZip, "vendor-malformed");
        var response = await _client.SendAsync(upload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var rejected = await db.ProductReleases.SingleAsync(release => release.ProductId == draft.Id);
        Assert.Equal("rejected", rejected.Status);
        Assert.StartsWith("quarantine/", rejected.ArtifactStorageKey);
        Assert.Null(rejected.PublishedAtUtc);
        Assert.Contains("malformed", rejected.ValidationEvidenceJson, StringComparison.OrdinalIgnoreCase);

        var catalogueResponse = await _client.GetAsync($"/api/catalogue/products/{draft.Slug}");
        Assert.Equal(HttpStatusCode.NotFound, catalogueResponse.StatusCode);
    }

    [Fact]
    public async Task Upload_over_configured_package_limit_is_rejected_before_quarantine()
    {
        var draft = await CreateDraftAsync("vendor-too-large");
        var oversized = new byte[1025];
        RandomNumberGenerator.Fill(oversized);
        var manifest = CreateManifest(draft.Slug, "1.0.0", oversized);

        using var upload = CreateUploadRequest(draft.Id, manifest, oversized, "vendor-too-large");
        var response = await _client.SendAsync(upload);
        Assert.True(
            response.StatusCode == HttpStatusCode.RequestEntityTooLarge,
            $"Expected HTTP 413, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.ProductReleases.AnyAsync(release => release.ProductId == draft.Id));
    }

    [Fact]
    public async Task Checksum_validation_failure_is_recorded_and_cannot_be_published()
    {
        var draft = await CreateDraftAsync("vendor-invalid-digest");
        var package = CreateZip();
        var manifest = CreateManifest(draft.Slug, "1.0.0", package) with { Sha256 = new string('0', 64) };

        using var upload = CreateUploadRequest(draft.Id, manifest, package, "vendor-invalid-digest");
        var response = await _client.SendAsync(upload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var rejected = await db.ProductReleases.SingleAsync(release => release.ProductId == draft.Id);
        Assert.Equal("rejected", rejected.Status);
        Assert.Contains("SHA-256", rejected.ValidationEvidenceJson, StringComparison.Ordinal);

        using var publish = CreateRequest(
            HttpMethod.Post,
            $"/api/product-factory/products/{draft.Id}/versions/1.0.0/publish",
            null,
            "reviewer",
            "product-publisher");
        var publishResponse = await _client.SendAsync(publish);
        Assert.Equal(HttpStatusCode.Conflict, publishResponse.StatusCode);
    }

    [Fact]
    public async Task Validated_version_requires_publisher_role_before_catalogue_publication()
    {
        var draft = await CreateDraftAsync("vendor-publish");
        var package = CreateZip();
        var manifest = CreateManifest(draft.Slug, "1.0.0", package);
        using var upload = CreateUploadRequest(draft.Id, manifest, package, "vendor-publish");
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(upload)).StatusCode);

        using var vendorPublish = CreateRequest(
            HttpMethod.Post,
            $"/api/product-factory/products/{draft.Id}/versions/1.0.0/publish",
            null,
            "vendor-publish",
            "vendor");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(vendorPublish)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/catalogue/products/{draft.Slug}")).StatusCode);

        using var reviewerPublish = CreateRequest(
            HttpMethod.Post,
            $"/api/product-factory/products/{draft.Id}/versions/1.0.0/publish",
            null,
            "reviewer",
            "product-publisher");
        var publishedResponse = await _client.SendAsync(reviewerPublish);
        Assert.Equal(HttpStatusCode.OK, publishedResponse.StatusCode);
        var published = await publishedResponse.Content.ReadFromJsonAsync<ProductReleaseResponse>();
        Assert.NotNull(published);
        Assert.Equal("published", published.Status);

        var catalogueResponse = await _client.GetAsync($"/api/catalogue/products/{draft.Slug}");
        Assert.Equal(HttpStatusCode.OK, catalogueResponse.StatusCode);
    }

    private async Task<ProductDraftResponse> CreateDraftAsync(string subject)
    {
        var request = CreateRequest(
            HttpMethod.Post,
            "/api/product-factory/products",
            new CreateProductRequest($"product-{Guid.NewGuid():N}", "Test engineering product", "A test package."),
            subject,
            "vendor");
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProductDraftResponse>())!;
    }

    private static HttpRequestMessage CreateUploadRequest(
        Guid productId,
        ProductManifest manifest,
        byte[] package,
        string subject)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(JsonSerializer.Serialize(manifest)), "manifest");
        var content = new ByteArrayContent(package);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        form.Add(content, "package", "product.zip");

        var request = new HttpRequestMessage(
            HttpMethod.Post, $"/api/product-factory/products/{productId}/versions")
        {
            Content = form
        };
        SetTestIdentity(request, subject, "vendor");
        return request;
    }

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        object? body,
        string? subject,
        string? roles = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (subject is not null)
            SetTestIdentity(request, subject, roles);
        return request;
    }

    private static void SetTestIdentity(HttpRequestMessage request, string subject, string? roles)
    {
        request.Headers.Add("X-Test-Subject", subject);
        if (roles is not null)
            request.Headers.Add("X-Test-Roles", roles);
    }

    private static ProductManifest CreateManifest(string slug, string version, byte[] package) => new(
        "1.0",
        slug,
        version,
        "Test engineering product",
        "A structurally validated sample package.",
        "mlops",
        "zip",
        "product.zip",
        Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant());

    private static byte[] CreateZip()
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        using (var writer = new StreamWriter(archive.CreateEntry("README.md").Open()))
            writer.WriteLine("Validated package fixture. No commands are executed.");
        return output.ToArray();
    }
}
