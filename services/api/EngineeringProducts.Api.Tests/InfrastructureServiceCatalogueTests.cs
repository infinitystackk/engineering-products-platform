using System.Text.Json;
using EngineeringProducts.Api.IaC;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class InfrastructureServiceCatalogueTests
{
    [Fact]
    public void Catalogue_exposes_pinned_multi_cloud_source_without_claiming_validation_or_deployment()
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(InfrastructureServiceCatalogue.Get()));
        var implementation = document.RootElement.GetProperty("implementation");

        Assert.Equal("https://github.com/Ravi-kumar532/terraform-iac", implementation.GetProperty("repository").GetString());
        Assert.Equal("9edf5fb13b0fcd230f8dad406320202f513da6c6", implementation.GetProperty("revision").GetString());
        Assert.Equal("integrated-unvalidated", implementation.GetProperty("status").GetString());
        Assert.Equal("pending-ci", implementation.GetProperty("validation").GetString());
        Assert.Equal("disabled", implementation.GetProperty("deployment").GetString());
        Assert.Equal(51, implementation.GetProperty("moduleCounts").GetProperty("total").GetInt32());
    }
}
