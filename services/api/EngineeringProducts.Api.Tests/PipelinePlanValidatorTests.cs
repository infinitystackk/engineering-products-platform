using EngineeringProducts.Api.DevOps;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class PipelinePlanValidatorTests
{
    private const string ValidPlan = """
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
        { "name": "security-scan", "type": "scan", "enabled": true },
        { "name": "publish", "type": "package", "enabled": true },
        { "name": "deploy-production", "type": "deploy", "environment": "production", "enabled": true }
      ]
    }
    """;

    [Fact]
    public void Accepts_valid_multi_environment_federated_pipeline_plan()
    {
        var result = PipelinePlanValidator.Validate(ValidPlan);
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Rejects_inline_script_or_secret_fields()
    {
        var json = ValidPlan.Replace("\"provider\": \"github-actions\",",
            "\"provider\": \"github-actions\", \"script\": \"echo secret\",", StringComparison.Ordinal);
        var result = PipelinePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("not supported", StringComparison.Ordinal));
    }

    [Fact]
    public void Requires_approval_for_production()
    {
        var json = ValidPlan.Replace("\"approvalRequired\": true", "\"approvalRequired\": false", StringComparison.Ordinal);
        var result = PipelinePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("approval gate", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_deployment_to_undeclared_environment()
    {
        var json = ValidPlan.Replace("\"environment\": \"production\"", "\"environment\": \"sandbox\"", StringComparison.Ordinal);
        var result = PipelinePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("declared environment", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_enabled_deployment_without_environment_target()
    {
        var json = ValidPlan.Replace(", \"environment\": \"production\"", string.Empty, StringComparison.Ordinal);
        var result = PipelinePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("required for enabled deploy stages", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_stages_out_of_order()
    {
        var json = ValidPlan
            .Replace("\"name\": \"build\", \"type\": \"build\"", "\"name\": \"TEMP\", \"type\": \"TEMP\"", StringComparison.Ordinal)
            .Replace("\"name\": \"security-scan\", \"type\": \"scan\"", "\"name\": \"build\", \"type\": \"build\"", StringComparison.Ordinal)
            .Replace("\"name\": \"TEMP\", \"type\": \"TEMP\"", "\"name\": \"security-scan\", \"type\": \"scan\"", StringComparison.Ordinal);

        Assert.NotEqual(ValidPlan, json);
        var result = PipelinePlanValidator.Validate(json);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("follow validate, build", StringComparison.Ordinal));
    }
}
