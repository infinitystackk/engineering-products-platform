using System.IO.Compression;
using System.Security.Cryptography;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.ProductFactory.Worker;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class DeterministicProductPackageBuilderTests
{
    [Fact]
    public async Task Repeated_builds_produce_identical_archive_and_manifest_digest()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var source = Path.Combine(root, "source");
            var outputOne = Path.Combine(root, "output-one");
            var outputTwo = Path.Combine(root, "output-two");
            Directory.CreateDirectory(Path.Combine(source, "docs"));
            await File.WriteAllTextAsync(Path.Combine(source, "README.md"), "# Sample product\n");
            await File.WriteAllTextAsync(Path.Combine(source, "docs", "architecture.md"), "Architecture notes\n");

            var builder = new DeterministicProductPackageBuilder(new ProductPackageInspector());
            var request = ValidRequest();

            var first = await builder.BuildAsync(source, outputOne, request);
            var second = await builder.BuildAsync(source, outputTwo, request);

            var firstBytes = await File.ReadAllBytesAsync(first.ArtifactPath);
            var secondBytes = await File.ReadAllBytesAsync(second.ArtifactPath);
            Assert.Equal(firstBytes, secondBytes);
            Assert.Equal(first.Sha256, second.Sha256);
            Assert.Equal(first.Sha256, Convert.ToHexString(SHA256.HashData(firstBytes)).ToLowerInvariant());
            Assert.Equal(first.Sha256, first.Manifest.Sha256);
            Assert.Equal(2, first.FileCount);

            var manifestJson = await File.ReadAllTextAsync(first.ManifestPath);
            Assert.Contains("\"schemaVersion\": \"1.0\"", manifestJson, StringComparison.Ordinal);
            Assert.DoesNotContain("product-manifest.json", ReadArchiveNames(first.ArtifactPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Rebuilding_identical_version_is_idempotent_and_changed_content_cannot_replace_it()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var source = Path.Combine(root, "source");
            var output = Path.Combine(root, "output");
            Directory.CreateDirectory(source);
            var sourceFile = Path.Combine(source, "README.md");
            await File.WriteAllTextAsync(sourceFile, "version one\n");

            var builder = new DeterministicProductPackageBuilder(new ProductPackageInspector());
            var request = ValidRequest();
            var first = await builder.BuildAsync(source, output, request);
            var originalArtifact = await File.ReadAllBytesAsync(first.ArtifactPath);
            var originalManifest = await File.ReadAllBytesAsync(first.ManifestPath);

            var repeated = await builder.BuildAsync(source, output, request);
            Assert.Equal(first.Sha256, repeated.Sha256);
            Assert.Equal(originalArtifact, await File.ReadAllBytesAsync(first.ArtifactPath));

            await File.WriteAllTextAsync(sourceFile, "changed content for same version\n");
            await Assert.ThrowsAsync<InvalidOperationException>(() => builder.BuildAsync(source, output, request));
            Assert.Equal(originalArtifact, await File.ReadAllBytesAsync(first.ArtifactPath));
            Assert.Equal(originalManifest, await File.ReadAllBytesAsync(first.ManifestPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Archive_entries_are_sorted_and_have_normalized_timestamps()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var source = Path.Combine(root, "source");
            Directory.CreateDirectory(Path.Combine(source, "z-folder"));
            Directory.CreateDirectory(Path.Combine(source, "a-folder"));
            await File.WriteAllTextAsync(Path.Combine(source, "z-folder", "z.txt"), "z");
            await File.WriteAllTextAsync(Path.Combine(source, "a-folder", "a.txt"), "a");

            var result = await new DeterministicProductPackageBuilder(new ProductPackageInspector())
                .BuildAsync(source, Path.Combine(root, "output"), ValidRequest());

            using var archive = ZipFile.OpenRead(result.ArtifactPath);
            var entries = archive.Entries.ToArray();
            Assert.Equal(new[] { "a-folder/a.txt", "z-folder/z.txt" }, entries.Select(x => x.FullName));
            Assert.All(entries, entry => Assert.Equal(new DateTime(1980, 1, 1, 0, 0, 0), entry.LastWriteTime.DateTime));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Empty_source_directory_is_rejected()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var source = Path.Combine(root, "source");
            Directory.CreateDirectory(source);
            var builder = new DeterministicProductPackageBuilder(new ProductPackageInspector());

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                builder.BuildAsync(source, Path.Combine(root, "output"), ValidRequest()));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Invalid_build_request_is_rejected_before_output_is_created()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var source = Path.Combine(root, "source");
            Directory.CreateDirectory(source);
            await File.WriteAllTextAsync(Path.Combine(source, "README.md"), "content");
            var output = Path.Combine(root, "output");
            var invalid = ValidRequest() with { ProductSlug = "../escape" };

            await Assert.ThrowsAsync<ArgumentException>(() =>
                new DeterministicProductPackageBuilder(new ProductPackageInspector())
                    .BuildAsync(source, output, invalid));

            Assert.False(Directory.Exists(output));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task Unsupported_archive_format_is_rejected()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var source = Path.Combine(root, "source");
            Directory.CreateDirectory(source);
            await File.WriteAllTextAsync(Path.Combine(source, "README.md"), "content");

            await Assert.ThrowsAsync<ArgumentException>(() =>
                new DeterministicProductPackageBuilder(new ProductPackageInspector())
                    .BuildAsync(source, Path.Combine(root, "output"), ValidRequest() with { PackageFormat = "tar.gz" }));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static ProductBuildRequest ValidRequest() => new(
        "sample-engineering-product",
        "1.0.0",
        "Sample Engineering Product",
        "A deterministic package build test.",
        "cloud-infrastructure");

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"product-factory-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static string[] ReadArchiveNames(string artifactPath)
    {
        using var archive = ZipFile.OpenRead(artifactPath);
        return archive.Entries.Select(entry => entry.FullName).ToArray();
    }
}
