using System.Net;
using Azure;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using System.Security.Cryptography;
using System.Text;
using EngineeringProducts.Api.Products.Application;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class ProductArtifactStorageTests
{
    [Fact]
    public async Task Azure_upload_uses_create_only_and_retrieval_preserves_authorization_failure()
    {
        using var transport = new BlobTransportFixture();
        using var http = new HttpClient(transport);
        var options = new BlobClientOptions { Transport = new HttpClientTransport(http) };
        options.Retry.MaxRetries = 0;
        var blob = new BlobClient(new Uri("https://fixture.blob.core.windows.net/quarantine/test.zip"), options);
        await using var package = new MemoryStream([1, 2, 3]);
        var collision = await Assert.ThrowsAsync<IOException>(() => AzureBlobArtifactStorage.UploadAsync(
            blob, package, "candidate", CancellationToken.None));
        Assert.Equal(412, Assert.IsType<RequestFailedException>(collision.InnerException).Status);
        var denied = await Assert.ThrowsAsync<RequestFailedException>(() => AzureBlobArtifactStorage.OpenReadAsync(
            blob, CancellationToken.None));
        Assert.Equal(403, denied.Status);
    }

    private sealed class BlobTransportFixture : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal("/quarantine/test.zip", request.RequestUri!.AbsolutePath);
            if (request.Method == HttpMethod.Put)
            {
                Assert.Equal("*", Assert.Single(request.Headers.GetValues("If-None-Match")));
                Assert.Equal("candidate", Assert.Single(request.Headers.GetValues("x-ms-meta-stage")));
                Assert.Equal(Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 })).ToLowerInvariant(),
                    Assert.Single(request.Headers.GetValues("x-ms-meta-sha256")));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PreconditionFailed));
            }
            Assert.True(request.Method == HttpMethod.Head || request.Method == HttpMethod.Get);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
        }
    }

    [Fact]
    public async Task Azure_blob_uses_private_containers_and_fails_closed_without_an_account()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ProductRegistry:StorageProvider"] = "AzureBlob",
            ["ProductRegistry:AzureBlobAccount"] = "engprodartifacts",
        }).Build();
        var environment = new TestEnvironment("/tmp/artifact-storage-test");
        Assert.Equal("azureblob://engprodartifacts/quarantine/owner-artifacts/tenant/product/package.zip",
            ProductArtifactStorage.Resolve(configuration, environment, "owner-artifacts/tenant/product/package.zip"));
        Assert.Equal("azureblob://engprodartifacts/quarantine/validated-artifacts/product.zip",
            ProductArtifactStorage.Resolve(configuration, environment, "validated-artifacts/product.zip"));
        Assert.Equal("azureblob://engprodartifacts/published/delivery-products/product.zip",
            ProductArtifactStorage.Resolve(configuration, environment, "delivery-products/product.zip"));
        Assert.Null(ProductArtifactStorage.Resolve(configuration, environment, "owner-artifacts/tenant/../package.zip"));
        Assert.Null(ProductArtifactStorage.Resolve(configuration, environment, "delivery-products/%2e%2e/package.zip"));
        Assert.Null(ProductArtifactStorage.CreateAuthorizedDownloadUrl(configuration, environment,
            "delivery-products/product.zip", TimeSpan.FromMinutes(1)));

        configuration["ProductRegistry:AzureBlobAccount"] = null;
        Assert.Null(ProductArtifactStorage.Resolve(configuration, environment, "delivery-products/product.zip"));
        await using var source = new MemoryStream([1, 2, 3]);
        await Assert.ThrowsAsync<IOException>(() => ProductArtifactStorage.StoreOwnerUploadAsync(
            configuration, environment, Guid.NewGuid(), Guid.NewGuid(), source, CancellationToken.None));
    }

    [Fact]
    public void S3_resolution_maps_artifact_classes_to_private_prefixes_and_rejects_traversal()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ProductRegistry:StorageProvider"] = "S3",
            ["ProductRegistry:S3Bucket"] = "private-marketplace-artifacts"
        }).Build();
        var environment = new TestEnvironment("/tmp/artifact-storage-test");

        Assert.Equal("s3://private-marketplace-artifacts/candidate/tenant/product/package.zip",
            ProductArtifactStorage.Resolve(configuration, environment, "owner-artifacts/tenant/product/package.zip"));
        Assert.Equal("s3://private-marketplace-artifacts/published/product-1.0.0.zip",
            ProductArtifactStorage.Resolve(configuration, environment, "delivery-products/product-1.0.0.zip"));
        Assert.Null(ProductArtifactStorage.Resolve(configuration, environment, "owner-artifacts/tenant/../secret.zip"));
        Assert.Null(ProductArtifactStorage.Resolve(configuration, environment, "/absolute/package.zip"));
    }

    [Fact]
    public async Task Local_upload_remains_readable_and_checksum_verified()
    {
        var root = Path.Combine(Path.GetTempPath(), "artifact-storage-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ProductRegistry:UploadArtifactsPath"] = Path.Combine(root, "uploads")
            }).Build();
            var environment = new TestEnvironment(root);
            var content = Encoding.UTF8.GetBytes("private package fixture");
            await using var input = new MemoryStream(content);
            var relativePath = await ProductArtifactStorage.StoreOwnerUploadAsync(configuration, environment,
                Guid.NewGuid(), Guid.NewGuid(), input, CancellationToken.None);
            var resolved = ProductArtifactStorage.Resolve(configuration, environment, relativePath);

            Assert.NotNull(resolved);
            Assert.True(await ProductArtifactStorage.VerifySha256Async(resolved!, Convert.ToHexString(SHA256.HashData(content)), CancellationToken.None));
            Assert.False(await ProductArtifactStorage.VerifySha256Async(resolved!, new string('0', 64), CancellationToken.None));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class TestEnvironment(string contentRoot) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "EngineeringProducts.Api.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = contentRoot;
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
