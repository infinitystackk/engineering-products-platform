using EngineeringProducts.Api.IaC;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class InfrastructurePlanValidatorTests
{
    private const string ValidPlan = """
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
      "resourceTypes": ["network", "container-registry"]
    }
    """;

    [Fact]
    public void Accepts_valid_multi_cloud_plan_contract()
    {
        var result = InfrastructurePlanValidator.Validate(ValidPlan);
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData("azure")]
    [InlineData("aws")]
    [InlineData("gcp")]
    public void Accepts_each_supported_cloud_provider(string provider)
    {
        var json = ValidPlan.Replace("\"azure\"", $"\{provider}\"", StringComparison.Ordinal);
        var result = InfrastructurePlanValidator.Validate(json);
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public void Rejects_production_without_approval()
    {
        var json = ValidPlan.Replace("\"dev\"", "\"production\"", StringComparison.Ordinal)
            .Replace("\"approvalRequired\": false", "\"approvalRequired\": false", StringComparison.Ordinal);
        var result = InfrastructurePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("approval gate", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_local_or_unlocked_state()
    {
        var json = ValidPlan.Replace("\"backend\": \"remote\"", "\"backend\": \"local\"", StringComparison.Ordinal);
        var result = InfrastructurePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("backend must be remote", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_credentials_and_arbitrary_commands()
    {
        var json = ValidPlan.Replace("\"provider\": \"azure\",",
            "\"provider\": \"azure\", \"accessKey\": \"not-allowed\",", StringComparison.Ordinal);
        var result = InfrastructurePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("not supported", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_duplicate_resource_capabilities()
    {
        var json = ValidPlan.Replace("\"network\", \"container-registry\"", "\"network\", \"network\"", StringComparison.Ordinal);
        var result = InfrastructurePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("duplicate capability", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_path_traversal_in_state_key()
    {
        var json = ValidPlan.Replace("engineering/dev/azure/network.tfstate", "engineering/../../prod.tfstate", StringComparison.Ordinal);
        var result = InfrastructurePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("state.key", StringComparison.Ordinal));
    }
}
