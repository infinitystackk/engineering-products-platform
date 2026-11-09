using System.Text.Json;
using EngineeringProducts.Api.IaC;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class InfrastructureServiceCatalogueTests
{
    [Fact]
    public void Catalogue_exposes_all_51_pinned_source_modules_without_claiming_validation_or_deployment()
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(InfrastructureServiceCatalogue.Get()));
        var root = document.RootElement;
        var implementation = root.GetProperty("implementation");

        Assert.Equal("https://github.com/Ravi-kumar532/terraform-iac", implementation.GetProperty("repository").GetString());
        Assert.Equal("9edf5fb13b0fcd230f8dad406320202f513da6c6", implementation.GetProperty("revision").GetString());
        Assert.Equal("integrated-unvalidated", implementation.GetProperty("status").GetString());
        Assert.Equal("pending-ci", implementation.GetProperty("validation").GetString());
        Assert.Equal("disabled", implementation.GetProperty("deployment").GetString());
        Assert.Equal(51, implementation.GetProperty("moduleCounts").GetProperty("total").GetInt32());

        var providers = root.GetProperty("providers").EnumerateArray().ToArray();
        Assert.Equal(new[] { 19, 16, 16 }, providers.Select(x => x.GetProperty("modules").GetArrayLength()).ToArray());

        var modules = providers.SelectMany(provider =>
            provider.GetProperty("modules").EnumerateArray().Select(module => new
            {
                Provider = provider.GetProperty("id").GetString(),
                Module = module
            })).ToArray();

        Assert.Equal(51, modules.Length);
        Assert.Equal(51, modules.Select(x => $"{x.Provider}/{x.Module.GetProperty("id").GetString()}").Distinct().Count());

        foreach (var item in modules)
        {
            Assert.Equal("implemented-validation-only", item.Module.GetProperty("maturity").GetString());
            Assert.Equal("pending-ci", item.Module.GetProperty("validationStatus").GetString());
            Assert.Contains($"/providers/{item.Provider}/module/{item.Module.GetProperty("id").GetString()}",
                item.Module.GetProperty("terraformModulePath").GetString());
        }
    }
}
