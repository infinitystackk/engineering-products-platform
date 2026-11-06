using System.IO.Compression;
using System.Security.Cryptography;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Factory;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class ProductPackageInspectorTests
{
    [Fact]
    public async Task Valid_zip_with_matching_digest_is_accepted()
    {
        var bytes = CreateZip(("README.md", "A safe package"));
        var manifest = Manifest(bytes);

        var result = await new ProductPackageInspector().InspectAsync(manifest, new MemoryStream(bytes));

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.Equal(1, result.ArchiveEntryCount);
        Assert.Equal(bytes.Length, result.PackageBytes);
    }

    [Fact]
    public async Task Package_with_mismatched_digest_is_rejected()
    {
        var bytes = CreateZip(("README.md", "A safe package"));
        var manifest = Manifest(bytes) with { Sha256 = new string('0', 64) };

        var result = await new ProductPackageInspector().InspectAsync(manifest, new MemoryStream(bytes));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("SHA-256", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("/absolute.txt")]
    [InlineData("folder/../../outside.txt")]
    [InlineData("C:/outside.txt")]
    public async Task Zip_with_unsafe_paths_is_rejected(string path)
    {
        var bytes = CreateZip((path, "unsafe"));
        var result = await new ProductPackageInspector().InspectAsync(Manifest(bytes), new MemoryStream(bytes));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("unsafe path", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Package_larger_than_configured_limit_is_rejected()
    {
        var bytes = CreateZip(("README.md", "more than a tiny limit"));
        var inspector = new ProductPackageInspector(new ProductPackageInspectionOptions
        {
            MaxPackageBytes = 10,
            MaxArchiveEntries = 10,
            MaxExpandedBytes = 100,
            MaxEntryBytes = 100
        });

        var result = await inspector.InspectAsync(Manifest(bytes), new MemoryStream(bytes));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("package exceeds", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Archive_with_too_many_entries_is_rejected()
    {
        var bytes = CreateZip(("one.txt", "1"), ("two.txt", "2"));
        var inspector = new ProductPackageInspector(new ProductPackageInspectionOptions
        {
            MaxPackageBytes = 1024 * 1024,
            MaxArchiveEntries = 1,
            MaxExpandedBytes = 1024,
            MaxEntryBytes = 1024
        });

        var result = await inspector.InspectAsync(Manifest(bytes), new MemoryStream(bytes));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("entry limit", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Archive_with_expanded_entry_over_limit_is_rejected()
    {
        var bytes = CreateZip(("large.txt", new string('x', 200)));
        var inspector = new ProductPackageInspector(new ProductPackageInspectionOptions
        {
            MaxPackageBytes = 1024 * 1024,
            MaxArchiveEntries = 10,
            MaxExpandedBytes = 1024,
            MaxEntryBytes = 100
        });

        var result = await inspector.InspectAsync(Manifest(bytes), new MemoryStream(bytes));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("per-entry size", StringComparison.OrdinalIgnoreCase));
    }

    private static byte[] CreateZip(params (string Path, string Content)[] entries)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in entries)
            {
                var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
                using var writer = new StreamWriter(entry.Open());
                writer.Write(content);
            }
        }
        return output.ToArray();
    }

    private static ProductManifest Manifest(byte[] bytes) => new(
        "1.0",
        "sample-engineering-product",
        "1.0.0",
        "Sample Engineering Product",
        "Test package for ingestion validation.",
        "cloud-infrastructure",
        "zip",
        "sample-engineering-product-1.0.0.zip",
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
}
