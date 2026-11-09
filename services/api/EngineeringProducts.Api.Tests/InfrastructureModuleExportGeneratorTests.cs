using System.IO.Compression;
using EngineeringProducts.Api.IaC;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class InfrastructureModuleExportGeneratorTests
{
    [Fact]
    public void Exports_selected_source_modules_with_bootstrap_and_environment_files()
    {
        var source = Path.Combine(Path.GetTempPath(), "iac-export-" + Guid.NewGuid().ToString("N"));
        var module = Path.Combine(source, "providers", "azure", "module", "vnet");
        Directory.CreateDirectory(module);
        File.WriteAllText(Path.Combine(module, "main.tf"), "resource \"azurerm_virtual_network\" \"this\" {}");
        File.WriteAllText(Path.Combine(module, "variables.tf"), "variable \"name\" { type = string }");
        File.WriteAllText(Path.Combine(module, "outputs.tf"), "output \"id\" { value = \"example\" }");
        try
        {
            const string request = """
            {"schemaVersion":"1.0","provider":"azure","environment":"dev","projectName":"platform-net","region":"eastus","selectedModules":["vnet"]}
            """;
            var result = InfrastructureModuleExportGenerator.Generate(request, source);
            Assert.True(result.IsValid, string.Join("; ", result.Errors));
            var package = Assert.IsType<InfrastructureModuleExportPackage>(result.Package);
            Assert.Equal(new[] { "vnet" }, package.ModuleIds);
            Assert.Contains("terraform-iac/bootstrap/main.tf", package.Files.Keys);
            Assert.Contains("terraform-iac/bootstrap/backend.tf", package.Files.Keys);
            Assert.Contains("terraform-iac/bootstrap/providers.tf", package.Files.Keys);
            Assert.Contains("terraform-iac/bootstrap/environments/dev/parameters.tf", package.Files.Keys);
            Assert.Contains("terraform-iac/bootstrap/environments/dev/parameters.tfvars", package.Files.Keys);
            Assert.Contains("terraform-iac/module/azure/vnet/main.tf", package.Files.Keys);
            Assert.Contains("var.azure_vnet_name", package.Files["terraform-iac/bootstrap/main.tf"]);
            using var archive = new ZipArchive(new MemoryStream(Convert.FromBase64String(package.PackageBase64)));
            Assert.Contains(archive.Entries, entry => entry.FullName == "terraform-iac/module/azure/vnet/main.tf");
        }
        finally { Directory.Delete(source, recursive: true); }
    }

    [Fact]
    public void Free_demo_export_is_limited_to_three_modules_and_excludes_full_provider_tree()
    {
        var source = Path.Combine(Path.GetTempPath(), "iac-demo-" + Guid.NewGuid().ToString("N"));
        foreach (var id in new[] { "vnet", "subnet", "storage", "keyvault" })
        {
            var module = Path.Combine(source, "providers", "azure", "module", id);
            Directory.CreateDirectory(module);
            File.WriteAllText(Path.Combine(module, "main.tf"), $"# {id}");
        }
        var providerRoot = Path.Combine(source, "providers", "azure");
        File.WriteAllText(Path.Combine(providerRoot, "main.tf"), "# full provider root");
        try
        {
            const string allowedRequest = """
            {"schemaVersion":"1.0","provider":"azure","environment":"dev","projectName":"platform-net","region":"eastus","selectedModules":["vnet","subnet","storage"]}
            """;
            var allowed = InfrastructureModuleExportGenerator.Generate(allowedRequest, source, maxSelectedModules: 3, includeProviderSource: false);
            Assert.True(allowed.IsValid, string.Join("; ", allowed.Errors));
            var package = Assert.IsType<InfrastructureModuleExportPackage>(allowed.Package);
            Assert.Equal(3, package.ModuleIds.Count);
            Assert.Contains("terraform-iac/module/azure/vnet/main.tf", package.Files.Keys);
            Assert.DoesNotContain(package.Files.Keys, path => path.StartsWith("terraform-iac/provider-source/", StringComparison.Ordinal));

            const string rejectedRequest = """
            {"schemaVersion":"1.0","provider":"azure","environment":"dev","projectName":"platform-net","region":"eastus","selectedModules":["vnet","subnet","storage","keyvault"]}
            """;
            var rejected = InfrastructureModuleExportGenerator.Generate(rejectedRequest, source, maxSelectedModules: 3, includeProviderSource: false);
            Assert.False(rejected.IsValid);
            Assert.Contains(rejected.Errors, error => error.Contains("at most 3 modules", StringComparison.Ordinal));
        }
        finally { Directory.Delete(source, recursive: true); }
    }

    [Fact]
    public void Rejects_unknown_module_paths_and_missing_source()
    {
        const string request = """
        {"schemaVersion":"1.0","provider":"azure","environment":"dev","projectName":"platform-net","region":"eastus","selectedModules":["does_not_exist"]}
        """;
        var result = InfrastructureModuleExportGenerator.Generate(request, Path.GetTempPath());
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("does not exist", StringComparison.Ordinal));
    }

    [Fact]
    public void Rejects_credentials_in_export_request()
    {
        const string request = """
        {"schemaVersion":"1.0","provider":"aws","environment":"dev","projectName":"platform-net","region":"us-east-1","selectedModules":["vpc"],"accessKey":"secret"}
        """;
        var result = InfrastructureModuleExportGenerator.Generate(request, Path.GetTempPath());
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("not supported", StringComparison.Ordinal));
    }
}
