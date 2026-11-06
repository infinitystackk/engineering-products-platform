using System.IO.Compression;
using System.Security.Cryptography;
using EngineeringProducts.Api.IaC;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class InfrastructureConfigurationGeneratorTests
{
    private const string AzureConfiguration = """
    {
      "schemaVersion": "1.0",
      "provider": "azure",
      "environment": "dev",
      "projectName": "platform-net",
      "region": "eastus",
      "networkCidr": "10.40.0.0/16",
      "subnetCidr": "10.40.1.0/24",
      "approvalRequired": false
    }
    """;

    [Theory]
    [InlineData("azure", "eastus", "azurerm", "azurerm_virtual_network")]
    [InlineData("aws", "us-east-1", "s3", "aws_vpc")]
    [InlineData("gcp", "us-central1", "gcs", "google_compute_network")]
    public void Generates_provider_native_package_without_running_terraform(
        string provider, string region, string backend, string resource)
    {
        var json = AzureConfiguration
            .Replace("azure", provider, StringComparison.Ordinal)
            .Replace("eastus", region, StringComparison.Ordinal);
        var result = InfrastructureConfigurationGenerator.Generate(json);

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        var package = Assert.IsType<InfrastructureConfigurationPackage>(result.Package);
        Assert.Equal("network-baseline", package.ModuleId);
        Assert.Equal("not-run", package.TerraformValidation);
        Assert.Equal("not-run", package.PlanStatus);
        Assert.Equal("not-deployed", package.ApplyStatus);
        Assert.False(package.ApplyEnabled);
        Assert.Contains($"backend \"{backend}\"", package.Files["versions.tf"]);
        Assert.Contains(resource, package.Files["modules/network-baseline/main.tf"]);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Convert.FromBase64String(package.PackageBase64))).ToLowerInvariant(), package.PackageSha256);
    }

    [Fact]
    public void Package_is_deterministic_and_contains_all_referenced_module_files()
    {
        var first = Assert.IsType<InfrastructureConfigurationPackage>(InfrastructureConfigurationGenerator.Generate(AzureConfiguration).Package);
        var second = Assert.IsType<InfrastructureConfigurationPackage>(InfrastructureConfigurationGenerator.Generate(AzureConfiguration).Package);
        Assert.Equal(first.PackageSha256, second.PackageSha256);

        using var stream = new MemoryStream(Convert.FromBase64String(first.PackageBase64));
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.Contains(archive.Entries, entry => entry.FullName == "modules/network-baseline/main.tf");
        Assert.Contains(archive.Entries, entry => entry.FullName == "backend.hcl.example");
    }

    [Fact]
    public void Backend_templates_use_remote_state_without_embedded_credentials()
    {
        var azure = Assert.IsType<InfrastructureConfigurationPackage>(InfrastructureConfigurationGenerator.Generate(AzureConfiguration).Package);
        var awsJson = AzureConfiguration.Replace("azure", "aws", StringComparison.Ordinal).Replace("eastus", "us-east-1", StringComparison.Ordinal);
        var aws = Assert.IsType<InfrastructureConfigurationPackage>(InfrastructureConfigurationGenerator.Generate(awsJson).Package);
        var gcpJson = AzureConfiguration.Replace("azure", "gcp", StringComparison.Ordinal).Replace("eastus", "us-central1", StringComparison.Ordinal);
        var gcp = Assert.IsType<InfrastructureConfigurationPackage>(InfrastructureConfigurationGenerator.Generate(gcpJson).Package);

        Assert.Contains("use_oidc = true", azure.Files["backend.hcl.example"]);
        Assert.Contains("use_azuread_auth = true", azure.Files["backend.hcl.example"]);
        Assert.Contains("use_lockfile = true", aws.Files["backend.hcl.example"]);
        Assert.Contains("prefix = \"platform-net/dev/network\"", gcp.Files["backend.hcl.example"]);
        Assert.DoesNotContain("access_key", aws.Files["backend.hcl.example"], StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("client_secret", azure.Files["backend.hcl.example"], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Production_requires_approval()
    {
        var json = AzureConfiguration
            .Replace("\"dev\"", "\"production\"", StringComparison.Ordinal);
        var result = InfrastructureConfigurationGenerator.Generate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("approval gate", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("10.41.1.0/24")]
    [InlineData("10.40.1.1/24")]
    [InlineData("::1/64")]
    public void Rejects_invalid_or_out_of_network_subnets(string subnet)
    {
        var result = InfrastructureConfigurationGenerator.Generate(
            AzureConfiguration.Replace("10.40.1.0/24", subnet, StringComparison.Ordinal));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("subnetCidr", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("10.40.0.0/24")]
    [InlineData("10.40.255.0/24")]
    public void Accepts_aligned_subnets_at_network_boundaries(string subnet)
    {
        var result = InfrastructureConfigurationGenerator.Generate(
            AzureConfiguration.Replace("10.40.1.0/24", subnet, StringComparison.Ordinal));

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public void Rejects_unknown_fields_and_unapproved_regions()
    {
        var withSecret = AzureConfiguration.Replace("\"provider\": \"azure\",", "\"provider\": \"azure\", \"clientSecret\": \"do-not-accept\",", StringComparison.Ordinal);
        var secretResult = InfrastructureConfigurationGenerator.Generate(withSecret);
        Assert.False(secretResult.IsValid);
        Assert.Contains(secretResult.Errors, error => error.Contains("not supported", StringComparison.Ordinal));

        var invalidRegion = AzureConfiguration.Replace("eastus", "unknown-region", StringComparison.Ordinal);
        var regionResult = InfrastructureConfigurationGenerator.Generate(invalidRegion);
        Assert.False(regionResult.IsValid);
        Assert.Contains(regionResult.Errors, error => error.Contains("region", StringComparison.Ordinal));
    }
}
