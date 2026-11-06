using EngineeringProducts.Api.Products.Contracts;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class ProductManifestValidatorTests
{
    [Fact]
    public void Valid_manifest_has_no_validation_errors()
    {
        var manifest = new ProductManifest(
            "1.0",
            "terraform-aws-baseline",
            "1.2.0",
            "Terraform AWS Baseline",
            "Reusable AWS infrastructure baseline.",
            "cloud-infrastructure",
            "zip",
            "terraform-aws-baseline-1.2.0.zip",
            new string('a', 64));

        Assert.Empty(ProductManifestValidator.Validate(manifest));
    }

    [Theory]
    [InlineData("../escape.zip")]
    [InlineData("nested/package.zip")]
    [InlineData("..")]
    public void Artifact_file_name_rejects_directory_components(string fileName)
    {
        var manifest = ValidManifest() with { ArtifactFileName = fileName };
        Assert.Contains(ProductManifestValidator.Validate(manifest),
            error => error.StartsWith("ArtifactFileName", StringComparison.Ordinal));
    }

    [Fact]
    public void Invalid_slug_version_format_and_digest_are_rejected()
    {
        var manifest = ValidManifest() with
        {
            ProductSlug = "Terraform_AWS",
            Version = "latest",
            PackageFormat = "exe",
            Sha256 = "not-a-digest"
        };

        var errors = ProductManifestValidator.Validate(manifest);

        Assert.Contains(errors, error => error.StartsWith("ProductSlug", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("Version", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("PackageFormat", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("Sha256", StringComparison.Ordinal));
    }

    private static ProductManifest ValidManifest() => new(
        "1.0", "terraform-aws-baseline", "1.2.0", "Terraform AWS Baseline",
        "Reusable AWS infrastructure baseline.", "cloud-infrastructure", "zip",
        "terraform-aws-baseline-1.2.0.zip", new string('a', 64));
}
