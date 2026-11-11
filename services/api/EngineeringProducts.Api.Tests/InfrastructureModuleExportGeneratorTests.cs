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
            var result = InfrastructureModuleExportGenerator.Generate(request, source, includeProviderSource: false);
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
            Assert.DoesNotContain(package.Files.Keys, path => path.StartsWith("terraform-iac/providers/azure/", StringComparison.Ordinal));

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
    [Fact]
    public void Rejects_incomplete_provider_root_when_complete_source_is_requested()
    {
        var source = Path.Combine(Path.GetTempPath(), "iac-incomplete-" + Guid.NewGuid().ToString("N"));
        var module = Path.Combine(source, "providers", "azure", "module", "vnet");
        Directory.CreateDirectory(module);
        File.WriteAllText(Path.Combine(module, "main.tf"), "# module");
        try
        {
            const string request = """
            {"schemaVersion":"1.0","provider":"azure","environment":"dev","projectName":"platform-net","region":"eastus","selectedModules":["vnet"]}
            """;
            var result = InfrastructureModuleExportGenerator.Generate(request, source, includeProviderSource: true);
            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, error => error.Contains("missing required file", StringComparison.Ordinal));
        }
        finally { Directory.Delete(source, recursive: true); }
    }
    [Theory]
    [InlineData("azure", "eastus", 19)]
    [InlineData("aws", "us-east-1", 16)]
    [InlineData("gcp", "us-central1", 16)]
    public void Exports_complete_provider_source_from_pinned_submodule(string provider, string region, int expectedModuleCount)
    {
        var sourceRoot = Environment.GetEnvironmentVariable("ENGINEXA_TERRAFORM_SOURCE_ROOT");
        if (string.IsNullOrWhiteSpace(sourceRoot)) return;

        var providerRoot = Path.Combine(sourceRoot, "providers", provider);
        var moduleRoot = Path.Combine(providerRoot, "module");
        Assert.True(Directory.Exists(moduleRoot), $"Pinned {provider} module source is missing.");
        var moduleIds = Directory.GetDirectories(moduleRoot).Select(Path.GetFileName).Where(x => x is not null).Cast<string>().OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(expectedModuleCount, moduleIds.Length);

        var request = System.Text.Json.JsonSerializer.Serialize(new
        {
            schemaVersion = "1.0", provider, environment = "dev", projectName = "enginexa-export", region, selectedModules = moduleIds
        });
        var result = InfrastructureModuleExportGenerator.Generate(request, sourceRoot, maxSelectedModules: 19, includeProviderSource: true);
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        var package = Assert.IsType<InfrastructureModuleExportPackage>(result.Package);
        Assert.Equal(moduleIds, package.ModuleIds.OrderBy(x => x, StringComparer.Ordinal).ToArray());

        foreach (var requiredRootFile in new[] { "main.tf", "variables.tf", "provider.tf", "backend.tf", "versions.tf" })
            Assert.Contains($"terraform-iac/providers/{provider}/{requiredRootFile}", package.Files.Keys);
        foreach (var environment in new[] { "dev", "qa", "staging", "prod" })
            Assert.Contains($"terraform-iac/providers/{provider}/environment/{environment}.tfvars.example", package.Files.Keys);

        var sourceFiles = Directory.EnumerateFiles(providerRoot, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        foreach (var sourceFile in sourceFiles)
        {
            var relative = Path.GetRelativePath(providerRoot, sourceFile).Replace(Path.DirectorySeparatorChar, '/');
            var archivePath = $"terraform-iac/providers/{provider}/{relative}";
            Assert.True(package.Files.TryGetValue(archivePath, out var exportedContent), $"Missing original source file: {relative}");
            Assert.Equal(File.ReadAllText(sourceFile), exportedContent);
        }

        Assert.Contains("Status: NOT RUN", package.Files["terraform-iac/VALIDATION_REPORT.md"]);
        Assert.Contains($"Module count: {expectedModuleCount}", package.Files["terraform-iac/VALIDATION_REPORT.md"]);
        Assert.Contains("\n", package.Files["terraform-iac/README.md"]);
        Assert.DoesNotContain("\\n", package.Files["terraform-iac/README.md"]);
        using (var archive = new ZipArchive(new MemoryStream(Convert.FromBase64String(package.PackageBase64))))
        {
            Assert.Contains(archive.Entries, entry => entry.FullName == $"terraform-iac/providers/{provider}/main.tf");
            Assert.Contains(archive.Entries, entry => entry.FullName == $"terraform-iac/providers/{provider}/module/{moduleIds[0]}/main.tf");
            Assert.DoesNotContain(archive.Entries, entry => entry.FullName.StartsWith("terraform-iac/bootstrap/", StringComparison.Ordinal));
            Assert.DoesNotContain(archive.Entries, entry => entry.FullName.StartsWith($"terraform-iac/module/{provider}/", StringComparison.Ordinal));
        }

        var outputDirectory = Environment.GetEnvironmentVariable("ENGINEXA_PROVIDER_EXPORT_OUTPUT_DIR");
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllBytes(Path.Combine(outputDirectory, $"{provider}.zip"), Convert.FromBase64String(package.PackageBase64));
        }
    }
}
