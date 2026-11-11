using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EngineeringProducts.Api.IaC;

public sealed record InfrastructureModuleExportResult(bool IsValid, IReadOnlyList<string> Errors, InfrastructureModuleExportPackage? Package);
public sealed record InfrastructureModuleExportPackage(string ConfigurationId, string Provider, string Environment, IReadOnlyList<string> ModuleIds, string PackageSha256, long PackageBytes, IReadOnlyDictionary<string, string> Files, string PackageBase64, string TerraformValidation, string ApplyStatus, bool ApplyEnabled);

/// <summary>Exports actual source files from the pinned Terraform submodule; never executes Terraform or provisions cloud resources.</summary>
public static class InfrastructureModuleExportGenerator
{
    private static readonly Regex Slug = new("^[a-z][a-z0-9-]{1,38}[a-z0-9]$", RegexOptions.CultureInvariant);
    private static readonly Regex ModulePattern = new("^[a-z0-9_]+$", RegexOptions.CultureInvariant);
    private static readonly HashSet<string> Providers = ["azure", "aws", "gcp"];
    private static readonly HashSet<string> Environments = ["dev", "test", "staging", "production"];

    public static InfrastructureModuleExportResult Generate(string json, string? sourceRoot, int maxSelectedModules = 19, bool includeProviderSource = true)
    {
        var errors = new List<string>();
        JsonDocument document;
        try { document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 }); }
        catch (JsonException) { return new(false, ["Export request must be valid JSON."], null); }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new(false, ["Export request must be a JSON object."], null);
            var allowed = new HashSet<string>(["schemaVersion", "provider", "environment", "projectName", "region", "selectedModules"], StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
                if (!allowed.Contains(property.Name)) errors.Add($"$.{property.Name} is not supported.");

            var schema = ReadString(root, "schemaVersion", errors);
            var provider = ReadString(root, "provider", errors);
            var environment = ReadString(root, "environment", errors);
            var project = ReadString(root, "projectName", errors);
            var region = ReadString(root, "region", errors);
            if (schema != "1.0") errors.Add("$.schemaVersion must equal 1.0.");
            if (provider is null || !Providers.Contains(provider)) errors.Add("$.provider must be azure, aws, or gcp.");
            if (environment is null || !Environments.Contains(environment)) errors.Add("$.environment must be dev, test, staging, or production.");
            if (project is null || !Slug.IsMatch(project)) errors.Add("$.projectName must be a 3-40 character lowercase slug.");
            if (region is null || !SupportedRegion(provider, region)) errors.Add("$.region is not supported for the selected provider.");

            var ids = new List<string>();
            if (!root.TryGetProperty("selectedModules", out var selected) || selected.ValueKind != JsonValueKind.Array)
                errors.Add("$.selectedModules must be an array.");
            else foreach (var item in selected.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString())) { errors.Add("Every selected module must be a non-empty string."); continue; }
                var id = item.GetString()!;
                if (!ModulePattern.IsMatch(id)) errors.Add($"Module ID '{id}' is invalid.");
                else if (ids.Contains(id, StringComparer.Ordinal)) errors.Add($"Module '{id}' is selected more than once.");
                else ids.Add(id);
            }
            if (ids.Count == 0) errors.Add("Select at least one module to export.");
            if (maxSelectedModules < 1 || maxSelectedModules > 19) throw new ArgumentOutOfRangeException(nameof(maxSelectedModules));
            if (ids.Count > maxSelectedModules) errors.Add($"An export may contain at most {maxSelectedModules} modules for one provider.");
            if (errors.Count > 0) return new(false, errors, null);
            if (string.IsNullOrWhiteSpace(sourceRoot) || !Directory.Exists(sourceRoot))
                return new(false, ["The pinned Terraform source is not mounted in the API runtime. Initialize the submodule and rebuild the API image."], null);

            var source = Path.GetFullPath(sourceRoot);
            var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var main = new StringBuilder();
            var variables = new StringBuilder();
            var tfvars = new StringBuilder();
            var seenVariables = new HashSet<string>(StringComparer.Ordinal);

            foreach (var id in ids)
            {
                var modulePath = Path.GetFullPath(Path.Combine(source, "providers", provider!, "module", id));
                if (!modulePath.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !Directory.Exists(modulePath))
                { errors.Add($"Module '{provider}/{id}' does not exist in the pinned Terraform source."); continue; }

                var moduleFiles = Directory.EnumerateFiles(modulePath, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                if (moduleFiles.Length == 0 || !moduleFiles.Any(x => x.EndsWith(".tf", StringComparison.Ordinal)))
                { errors.Add($"Module '{provider}/{id}' has no Terraform source files."); continue; }

                foreach (var file in moduleFiles)
                {
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                    { errors.Add($"Module '{provider}/{id}' contains a symbolic link and cannot be exported."); continue; }
                    if (new FileInfo(file).Length > 1024 * 1024)
                    { errors.Add($"Module '{provider}/{id}' contains a file larger than 1 MiB."); continue; }
                    var relative = Path.GetRelativePath(modulePath, file).Replace(Path.DirectorySeparatorChar, '/');
                    if (relative.Split('/').Any(x => x is "." or "..")) continue;
                    files[$"terraform-iac/module/{provider}/{id}/{relative}"] = File.ReadAllText(file, Encoding.UTF8);
                }

                var moduleName = $"{provider}_{id}".Replace('-', '_');
                main.AppendLine($"module \"{moduleName}\" {{");
                main.AppendLine($"  source = \"../module/{provider}/{id}\"");
                var variablesFile = Path.Combine(modulePath, "variables.tf");
                if (File.Exists(variablesFile))
                {
                    foreach (Match match in Regex.Matches(File.ReadAllText(variablesFile), """variable\s+"(?<name>[a-zA-Z0-9_-]+)"\s*\{""", RegexOptions.CultureInvariant))
                    {
                        var variableName = match.Groups["name"].Value;
                        var rootName = $"{provider}_{id}_{variableName}".Replace('-', '_').ToLowerInvariant();
                        if (seenVariables.Add(rootName))
                        {
                            variables.AppendLine($"variable \"{rootName}\" {{");
                            variables.AppendLine("  type     = any");
                            variables.AppendLine("  nullable = true");
                            variables.AppendLine("  default  = null");
                            variables.AppendLine("}");
                            variables.AppendLine();
                            tfvars.AppendLine($"{rootName} = null # Set the required value for module {provider}/{id}, input {variableName}.");
                        }
                        main.AppendLine($"  {variableName} = var.{rootName}");
                    }
                }
                main.AppendLine("}");
                main.AppendLine();
            }

            if (errors.Count > 0) return new(false, errors, null);

            var providerKey = provider switch { "azure" => "azurerm", "aws" => "aws", _ => "google" };
            var providerSource = provider switch { "azure" => "hashicorp/azurerm", "aws" => "hashicorp/aws", _ => "hashicorp/google" };
            var providerVersion = provider switch { "azure" => "~> 4.0", "aws" => "~> 6.0", _ => "~> 7.0" };
            var backend = provider switch { "azure" => "azurerm", "aws" => "s3", _ => "gcs" };
            var providerBlock = provider switch
            {
                "azure" => "provider \"azurerm\" {\n  features {}\n}\n",
                "aws" => "provider \"aws\" {\n  region = var.region\n}\n",
                _ => "provider \"google\" {\n  project = var.project_id\n  region  = var.region\n}\n"
            };
            var backendConfig = provider switch
            {
                "azure" => $"resource_group_name = \"REPLACE_WITH_STATE_RESOURCE_GROUP\"\nstorage_account_name = \"REPLACE_WITH_STATE_STORAGE_ACCOUNT\"\ncontainer_name = \"REPLACE_WITH_STATE_CONTAINER\"\nkey = \"{project}/{environment}/terraform.tfstate\"\nuse_oidc = true\nuse_azuread_auth = true\n",
                "aws" => $"bucket = \"REPLACE_WITH_STATE_BUCKET\"\nkey = \"{project}/{environment}/terraform.tfstate\"\nregion = \"REPLACE_WITH_STATE_REGION\"\nencrypt = true\nuse_lockfile = true\n",
                _ => $"bucket = \"REPLACE_WITH_VERSIONED_STATE_BUCKET\"\nprefix = \"{project}/{environment}\"\n"
            };

            files["terraform-iac/bootstrap/main.tf"] = main.ToString();
            files["terraform-iac/bootstrap/backend.tf"] = $"terraform {{\n  backend \"{backend}\" {{}}\n}}\n";
            files["terraform-iac/bootstrap/backend.hcl.example"] = backendConfig;
            files["terraform-iac/bootstrap/providers.tf"] = providerBlock;
            files["terraform-iac/bootstrap/versions.tf"] = $"terraform {{\n  required_version = \">= 1.10.0, < 2.0.0\"\n  required_providers {{\n    {providerKey} = {{\n      source = \"{providerSource}\"\n      version = \"{providerVersion}\"\n    }}\n  }}\n}}\n";
            files["terraform-iac/bootstrap/variables.tf"] =
                "variable \"region\" {\n  type = string\n}\n" +
                "variable \"project_id\" {\n  type = string\n  default = \"\"\n}\n" +
                "variable \"project_name\" {\n  type = string\n}\n" +
                "variable \"environment\" {\n  type = string\n}\n" +
                "variable \"tags\" {\n  type = map(string)\n  default = {}\n}\n\n" + variables;
            files["terraform-iac/bootstrap/outputs.tf"] = "# Add reviewed outputs after checking the selected modules outputs.tf files.\n";
            files[$"terraform-iac/bootstrap/environments/{environment}/parameters.tf"] = $"locals {{\n  environment_name = \"{environment}\"\n  project_name = \"{project}\"\n}}\n";
            files[$"terraform-iac/bootstrap/environments/{environment}/parameters.tfvars"] =
                $"project_name = \"{project}\"\nenvironment = \"{environment}\"\nregion = \"{region}\"\nproject_id = \"REPLACE_WITH_EXISTING_PROJECT_ID\"\n\n{tfvars}";
            files["terraform-iac/README.md"] = $"# {project} · {provider} · {environment}\n\nExported {ids.Count} selected Terraform modules from the pinned source repository.\n\nModules: {string.Join(", ", ids)}\n\nReview module inputs in bootstrap/environments/{environment}/parameters.tfvars and replace placeholders. Configure remote state separately using bootstrap/backend.hcl.example. Configure short-lived provider identity outside this package. The export API does not run Terraform, create state storage, or deploy resources.\n";
            files["terraform-iac/bootstrap/README.md"] = $"# Bootstrap\n\nSelected {ids.Count} modules. Review and populate environments/{environment}/parameters.tfvars, then configure backend.hcl.example with your existing remote state backend. From this directory run terraform init -backend-config=backend.hcl.example, terraform fmt -check -recursive, and terraform validate. Before planning, set every module input in environments/{environment}/parameters.tfvars and run terraform plan -var-file=environments/{environment}/parameters.tfvars. The API did not run these commands. No credentials or cloud resources are included.\n";

            // Full-provider export: retain the source repository's real root composition,
            // typed inputs, provider/backend/version files, environment examples and module tree.
            // This is intentionally additional to the generated review wrapper above.
            var providerRoot = Path.GetFullPath(Path.Combine(source, "providers", provider!));
            var moduleRoot = Path.Combine(providerRoot, "module");
            var providerModuleIds = Directory.Exists(moduleRoot)
                ? Directory.GetDirectories(moduleRoot).Select(Path.GetFileName).Where(x => x is not null).Cast<string>().ToHashSet(StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
            if (includeProviderSource && ids.Count == providerModuleIds.Count && ids.All(providerModuleIds.Contains))
            {
                foreach (var generatedFile in files.Keys.Where(path => path.StartsWith("terraform-iac/bootstrap/", StringComparison.Ordinal) || path.StartsWith($"terraform-iac/module/{provider}/", StringComparison.Ordinal)).ToArray())
                    files.Remove(generatedFile);
                foreach (var requiredFile in new[] { "main.tf", "variables.tf", "provider.tf", "backend.tf", "versions.tf" })
                    if (!File.Exists(Path.Combine(providerRoot, requiredFile)))
                        errors.Add($"Complete provider root is missing required file '{requiredFile}'.");
                foreach (var environment in new[] { "dev", "qa", "staging", "prod" })
                    if (!File.Exists(Path.Combine(providerRoot, "environment", $"{environment}.tfvars.example")))
                        errors.Add($"Complete provider root is missing the {environment} environment example.");

                var providerDirectories = Directory.EnumerateDirectories(providerRoot, "*", SearchOption.AllDirectories).ToArray();
                foreach (var directory in providerDirectories)
                {
                    var relativeDirectory = Path.GetRelativePath(providerRoot, directory).Replace(Path.DirectorySeparatorChar, '/');
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                        errors.Add($"Provider source contains a symbolic-link directory: {relativeDirectory}.");
                    if (relativeDirectory.Split('/').Any(part => part is ".git" or ".terraform"))
                        errors.Add($"Provider source contains a generated or VCS directory: {relativeDirectory}.");
                }

                long totalProviderBytes = 0;
                foreach (var sourceFile in Directory.EnumerateFiles(providerRoot, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                {
                    if ((File.GetAttributes(sourceFile) & FileAttributes.ReparsePoint) != 0)
                    { errors.Add($"Provider source contains a symbolic link: {Path.GetRelativePath(providerRoot, sourceFile)}."); continue; }
                    var relative = Path.GetRelativePath(providerRoot, sourceFile).Replace(Path.DirectorySeparatorChar, '/');
                    if (relative.Split('/').Any(x => x is "." or ".."))
                    { errors.Add($"Provider source path is unsafe: {relative}."); continue; }
                    var extension = Path.GetExtension(sourceFile);
                    if (extension is not (".tf" or ".hcl" or ".md" or ".example" or ".yaml" or ".yml" or ".json" or ".sh"))
                    { errors.Add($"Provider source file type is not allowed: {relative}."); continue; }
                    var fileBytes = new FileInfo(sourceFile).Length;
                    if (fileBytes > 1024 * 1024)
                    { errors.Add($"Provider source file exceeds 1 MiB: {relative}."); continue; }
                    totalProviderBytes += fileBytes;
                    if (totalProviderBytes > 20 * 1024 * 1024)
                    { errors.Add("Complete provider source exceeds the 20 MiB export limit."); break; }
                    files[$"terraform-iac/providers/{provider}/{relative}"] = File.ReadAllText(sourceFile, Encoding.UTF8);
                }
                var moduleList = string.Join(", ", ids.OrderBy(x => x, StringComparer.Ordinal));
                files["terraform-iac/PROVIDER-SOURCE.md"] =
                    "# Original provider source composition\n\n" +
                    "The complete original provider root is preserved under `providers/" + provider + "`. " +
                    "It includes the provider root composition, typed variables, provider/backend/version configuration, environment examples, and all module source directories. " +
                    "Run Terraform from that provider directory after reviewing and supplying environment values and configuring the backend. " +
                    "\n" +
                    "Pinned source revision: 9edf5fb13b0fcd230f8dad406320202f513da6c6\n";
                files["terraform-iac/README.md"] =
                    "# Full " + provider!.ToUpperInvariant() + " Terraform source export\n\n" +
                    "This archive contains the complete selected-provider source tree from the pinned Terraform repository.\n\n" +
                    "## Authoritative Terraform root\n\n" +
                    "Use `providers/" + provider + "` as the source root. It preserves the original `main.tf`, typed `variables.tf`, provider and backend configuration, version constraints, environment examples, and every provider module directory.\n\n" +
                    "Review the selected environment example, supply all required values, configure the backend and identity, then run Terraform validation in an isolated environment.\n\n" +
                    "## Provenance and validation\n\n" +
                    "Pinned source revision: `9edf5fb13b0fcd230f8dad406320202f513da6c6`. Terraform CLI validation was not run by this export endpoint. See `VALIDATION_REPORT.md`. No plan, apply, destroy, or cloud API operation was run.\n";
                files["terraform-iac/VALIDATION_REPORT.md"] =
                    "# Terraform export validation report\n\n" +
                    "- Status: NOT RUN — pending isolated CI validation\n" +
                    "- Terraform version target: 1.10.5\n" +
                    "- Source revision: `9edf5fb13b0fcd230f8dad406320202f513da6c6`\n" +
                    "- Provider: " + provider + "\n" +
                    "- Environment examples: dev, qa, staging, prod\n" +
                    "- Module count: " + ids.Count + "\n" +
                    "- Modules: " + moduleList + "\n" +
                    "- Terraform fmt/init/validate: NOT RUN by the API\n" +
                    "- Plan/apply/destroy: NOT RUN and not enabled\n\n" +
                    "Source inclusion is not validation or production approval. The isolated provider-export workflow replaces this report only after validating the exact extracted archive.\n";
            }
            if (errors.Count > 0) return new(false, errors, null);
            var archive = CreateZip(files);
            var package = new InfrastructureModuleExportPackage($"{project}-{environment}-{provider}-terraform-iac", provider!, environment!, ids, Convert.ToHexString(SHA256.HashData(archive)).ToLowerInvariant(), archive.LongLength, files, Convert.ToBase64String(archive), "not-run", "not-deployed", false);
            return new(true, [], package);
        }
    }

    private static string? ReadString(JsonElement root, string name, ICollection<string> errors)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        { errors.Add($"$.{name} must be a non-empty string."); return null; }
        return value.GetString();
    }

    private static bool SupportedRegion(string? provider, string region) => provider switch
    {
        "azure" => new[] { "eastus", "eastus2", "centralus", "northeurope", "westeurope" }.Contains(region, StringComparer.Ordinal),
        "aws" => new[] { "us-east-1", "us-west-2", "eu-west-1", "ap-southeast-1" }.Contains(region, StringComparer.Ordinal),
        "gcp" => new[] { "us-central1", "us-east1", "europe-west1", "asia-southeast1" }.Contains(region, StringComparer.Ordinal),
        _ => false
    };

    private static byte[] CreateZip(IReadOnlyDictionary<string, string> files)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var entry = archive.CreateEntry(file.Key, CompressionLevel.Optimal);
                entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var stream = entry.Open();
                using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                writer.Write(file.Value);
            }
        }
        return buffer.ToArray();
    }
}
