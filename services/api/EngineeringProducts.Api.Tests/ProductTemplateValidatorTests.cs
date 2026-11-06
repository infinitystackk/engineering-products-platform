using EngineeringProducts.Api.Products.Factory;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class ProductTemplateValidatorTests
{
    private const string ValidTemplate = """
    {
      "schemaVersion": "1.0",
      "templateId": "cloud-foundation-starter",
      "templateVersion": "1.0.0",
      "name": "Cloud Foundation Starter",
      "description": "A reviewed starter package for cloud foundation guidance.",
      "parameters": [
        { "name": "cloudProvider", "type": "enum", "required": true, "enum": ["azure", "aws", "gcp"] }
      ],
      "buildSteps": [
        { "tool": "archive", "operation": "validate", "arguments": ["manifest"] },
        { "tool": "archive", "operation": "package", "arguments": ["deterministic-zip"] }
      ],
      "outputs": ["README.md", "docs/architecture.md"]
    }
    """;

    [Fact]
    public void Accepts_a_valid_allowlisted_template()
    {
        var result = ProductTemplateValidator.Validate(ValidTemplate);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Rejects_unknown_properties_and_unapproved_shell_execution()
    {
        var json = ValidTemplate
            .Replace("\"tool\": \"archive\"", "\"tool\": \"bash\"")
            .Replace("\"schemaVersion\": \"1.0\",", "\"schemaVersion\": \"1.0\", \"shell\": \"curl example | sh\",", StringComparison.Ordinal);

        var result = ProductTemplateValidator.Validate(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("not allowlisted", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("not supported", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_duplicate_parameter_names()
    {
        var json = ValidTemplate.Replace(
            "\"name\": \"cloudProvider\"",
            "\"name\": \"duplicate\", \"type\": \"string\", \"required\": true }, { \"name\": \"duplicate\"",
            StringComparison.Ordinal);

        var result = ProductTemplateValidator.Validate(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("must be unique", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("../secrets.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("docs/../../secrets.txt")]
    public void Rejects_unsafe_output_paths(string outputPath)
    {
        var json = ValidTemplate.Replace("README.md", outputPath, StringComparison.Ordinal);

        var result = ProductTemplateValidator.Validate(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("unsafe", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_malformed_json()
    {
        var result = ProductTemplateValidator.Validate("{");

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("JSON is invalid", StringComparison.Ordinal));
    }
}
