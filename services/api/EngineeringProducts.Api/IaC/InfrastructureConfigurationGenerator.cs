using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EngineeringProducts.Api.IaC;

public sealed record InfrastructureGenerationResult(
    bool IsValid,
    IReadOnlyList<string> Errors,
    InfrastructureConfigurationPackage? Package);

public sealed record InfrastructureConfigurationPackage(
    string ConfigurationId,
    string Provider,
    string Environment,
    string ModuleId,
    string PackageSha256,
    long PackageBytes,
    IReadOnlyDictionary<string, string> Files,
    string PackageBase64,
    string TerraformValidation,
    string PlanStatus,
    string ApplyStatus,
    bool ApplyEnabled);

/// <summary>
/// Generates a deterministic, provider-native network-baseline package. This class never invokes
/// Terraform, reads credentials, contacts a cloud API, or persists generated state.
/// </summary>
public static partial class InfrastructureConfigurationGenerator
{
    private static readonly HashSet<string> RootFields =
    ["schemaVersion", "provider", "environment", "projectName", "region", "networkCidr", "subnetCidr", "approvalRequired"];
    private static readonly HashSet<string> Providers = ["azure", "aws", "gcp"];
    private static readonly HashSet<string> Environments = ["dev", "test", "staging", "production"];

    public static InfrastructureGenerationResult Generate(string json)
    {
        var errors = new List<string>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        }
        catch (JsonException)
        {
            return new(false, ["Configuration must be valid JSON."], null);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new(false, ["Configuration must be a JSON object."], null);

            foreach (var property in root.EnumerateObject())
                if (!RootFields.Contains(property.Name))
                    errors.Add($"$.{property.Name} is not supported. Credentials and provider-specific secrets are never accepted.");

            var schemaVersion = RequiredString(root, "schemaVersion", errors);
            var provider = RequiredString(root, "provider", errors);
            var environment = RequiredString(root, "environment", errors);
            var projectName = RequiredString(root, "projectName", errors);
            var region = RequiredString(root, "region", errors);
            var networkCidr = RequiredString(root, "networkCidr", errors);
            var subnetCidr = RequiredString(root, "subnetCidr", errors);
            var approvalRequired = root.TryGetProperty("approvalRequired", out var approval) &&
                                   approval.ValueKind == JsonValueKind.True;

            if (schemaVersion != "1.0") errors.Add("$.schemaVersion must equal 1.0.");
            if (provider is null || !Providers.Contains(provider)) errors.Add("$.provider must be azure, aws, or gcp.");
            if (environment is null || !Environments.Contains(environment)) errors.Add("$.environment must be dev, test, staging, or production.");
            if (projectName is null || !ProjectNameRegex().IsMatch(projectName))
                errors.Add("$.projectName must be a 3-40 character lowercase slug starting with a letter.");
            if (region is null || !IsSupportedRegion(provider, region))
                errors.Add("$.region is not in the supported region list for the selected provider.");
            if (!root.TryGetProperty("approvalRequired", out approval) || approval.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                errors.Add("$.approvalRequired must be a boolean.");
            if (environment == "production" && !approvalRequired)
                errors.Add("Production configurations require an approval gate.");

            if (networkCidr is not null && subnetCidr is not null &&
                !SubnetIsWithinNetwork(networkCidr, subnetCidr))
                errors.Add("$.subnetCidr must be a valid IPv4 subnet contained by networkCidr, with a smaller address range.");

            if (errors.Count > 0)
                return new(false, errors, null);

            var files = BuildFiles(provider!, environment!, projectName!, region!, networkCidr!, subnetCidr!);
            var archive = CreateDeterministicZip(files);
            var package = new InfrastructureConfigurationPackage(
                $"{projectName}-{environment}-{provider}-network",
                provider!,
                environment!,
                "network-baseline",
                Convert.ToHexString(SHA256.HashData(archive)).ToLowerInvariant(),
                archive.LongLength,
                files,
                Convert.ToBase64String(archive),
                "not-run",
                "not-run",
                "not-deployed",
                false);
            return new(true, [], package);
        }
    }

    private static string? RequiredString(JsonElement root, string name, ICollection<string> errors)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            errors.Add($"$.{name} must be a non-empty string.");
            return null;
        }

        return value.GetString();
    }

    private static bool IsSupportedRegion(string? provider, string region) => provider switch
    {
        "azure" => new[] { "eastus", "eastus2", "centralus", "northeurope", "westeurope" }.Contains(region, StringComparer.Ordinal),
        "aws" => new[] { "us-east-1", "us-west-2", "eu-west-1", "ap-southeast-1" }.Contains(region, StringComparer.Ordinal),
        "gcp" => new[] { "us-central1", "us-east1", "europe-west1", "asia-southeast1" }.Contains(region, StringComparer.Ordinal),
        _ => false
    };

    private static bool SubnetIsWithinNetwork(string network, string subnet)
    {
        if (!TryCidr(network, out var networkAddress, out var networkPrefix) ||
            !TryCidr(subnet, out var subnetAddress, out var subnetPrefix) ||
            networkPrefix is < 16 or > 24 || subnetPrefix <= networkPrefix || subnetPrefix > 30)
            return false;

        if (!IsPrivateIpv4(networkAddress) || !IsPrivateIpv4(subnetAddress))
            return false;

        var networkSize = 1UL << (32 - networkPrefix);
        var subnetSize = 1UL << (32 - subnetPrefix);
        var networkStart = (ulong)networkAddress;
        var subnetStart = (ulong)subnetAddress;
        var networkEnd = networkStart + networkSize - 1;
        var subnetEnd = subnetStart + subnetSize - 1;
        return networkStart % networkSize == 0 && subnetStart % subnetSize == 0 &&
               subnetStart > networkStart && subnetEnd < networkEnd &&
               subnetStart >= networkStart && subnetEnd <= networkEnd;
    }

    private static bool IsPrivateIpv4(uint address) =>
        (address & 0xff000000) == 0x0a000000 ||
        (address & 0xfff00000) == 0xac100000 ||
        (address & 0xffff0000) == 0xc0a80000;

    private static bool TryCidr(string value, out uint address, out int prefix)
    {
        address = 0;
        prefix = 0;
        var parts = value.Split('/', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var ip) ||
            ip.AddressFamily != AddressFamily.InterNetwork || !int.TryParse(parts[1], out prefix) || prefix is < 0 or > 32)
            return false;

        foreach (var octet in ip.GetAddressBytes())
            address = (address << 8) | octet;
        var size = 1UL << (32 - prefix);
        return address % size == 0;
    }

    private static IReadOnlyDictionary<string, string> BuildFiles(
        string provider, string environment, string projectName, string region, string networkCidr, string subnetCidr)
    {
        var providerSource = ProviderFiles(provider);
        var moduleArguments = provider switch
        {
            "azure" => "  resource_group_name = var.resource_group_name\n  location            = var.region\n  name                = local.network_name\n  address_space       = [var.network_cidr]\n  subnet_prefixes     = [var.subnet_cidr]\n  tags                = local.tags",
            "aws" => "  region      = var.region\n  name        = local.network_name\n  cidr_block  = var.network_cidr\n  subnet_cidr = var.subnet_cidr\n  tags        = local.tags",
            _ => "  project_id  = var.project_id\n  region      = var.region\n  name        = local.network_name\n  subnet_cidr = var.subnet_cidr"
        };

        var rootVariables = "variable \"project_name\" {\n  type = string\n}\n" +
            "variable \"environment\" {\n  type = string\n}\n" +
            "variable \"region\" {\n  type = string\n}\n" +
            "variable \"network_cidr\" {\n  type = string\n}\n" +
            "variable \"subnet_cidr\" {\n  type = string\n}\n" +
            (provider == "azure" ? "variable \"resource_group_name\" {\n  type = string\n}\n" : "") +
            (provider == "gcp" ? "variable \"project_id\" {\n  type = string\n}\n" : "") +
            "variable \"tags\" {\n  type = map(string)\n  default = {}\n}\n";

        var tfvars = $"project_name = \"{projectName}\"\nenvironment = \"{environment}\"\nregion = \"{region}\"\nnetwork_cidr = \"{networkCidr}\"\nsubnet_cidr = \"{subnetCidr}\"\n" +
            (provider == "azure" ? "resource_group_name = \"REPLACE_WITH_EXISTING_RESOURCE_GROUP\"\n" : "") +
            (provider == "gcp" ? "project_id = \"REPLACE_WITH_EXISTING_PROJECT_ID\"\n" : "");

        var backend = BackendFiles(provider, projectName, environment);
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["README.md"] = Readme(provider, environment, projectName),
            ["versions.tf"] = Versions(provider),
            ["provider.tf"] = ProviderConfig(provider),
            ["backend.hcl.example"] = backend,
            ["main.tf"] = $"locals {{\n  network_name = \"${{var.project_name}}-${{var.environment}}-network\"\n  tags = merge(var.tags, {{ project = var.project_name, environment = var.environment, managed_by = \"engineering-products-platform\" }})\n}}\n\nmodule \"network_baseline\" {{\n  source = \"./modules/network-baseline\"\n\n{moduleArguments}\n}}\n",
            ["outputs.tf"] = "output \"network_id\" {\n  description = \"Provider-native network identifier.\"\n  value = module.network_baseline.network_id\n}\n\noutput \"subnet_ids\" {\n  description = \"Provider-native subnet identifiers.\"\n  value = module.network_baseline.subnet_ids\n}\n",
            ["terraform.tfvars.example"] = tfvars,
            ["variables.tf"] = rootVariables,
            [$"modules/network-baseline/main.tf"] = providerSource.Main,
            [$"modules/network-baseline/outputs.tf"] = providerSource.Outputs,
            [$"modules/network-baseline/variables.tf"] = providerSource.Variables,
            [$"modules/network-baseline/versions.tf"] = providerSource.Versions
        };
        return files;
    }

    private static (string Main, string Variables, string Outputs, string Versions) ProviderFiles(string provider) => provider switch
    {
        "azure" => (
            "resource \"azurerm_virtual_network\" \"this\" {\n  name = var.name\n  location = var.location\n  resource_group_name = var.resource_group_name\n  address_space = var.address_space\n  tags = var.tags\n}\n\nresource \"azurerm_subnet\" \"this\" {\n  name = \"${var.name}-private-1\"\n  resource_group_name = var.resource_group_name\n  virtual_network_name = azurerm_virtual_network.this.name\n  address_prefixes = var.subnet_prefixes\n}\n",
            "variable \"resource_group_name\" {\n  description = \"Existing resource group; this module does not create it.\"\n  type = string\n  nullable = false\n}\nvariable \"location\" {\n  description = \"Azure region.\"\n  type = string\n  nullable = false\n}\nvariable \"name\" {\n  description = \"Network name.\"\n  type = string\n  nullable = false\n}\nvariable \"address_space\" {\n  description = \"VNet address ranges.\"\n  type = list(string)\n  nullable = false\n}\nvariable \"subnet_prefixes\" {\n  description = \"Private subnet ranges.\"\n  type = list(string)\n  nullable = false\n}\nvariable \"tags\" {\n  description = \"Ownership and environment tags.\"\n  type = map(string)\n  default = {}\n}\n",
            "output \"network_id\" {\n  description = \"Azure virtual network resource ID.\"\n  value = azurerm_virtual_network.this.id\n}\noutput \"subnet_ids\" {\n  description = \"Azure subnet resource IDs.\"\n  value = azurerm_subnet.this[*].id\n}\n",
            "terraform {\n  required_providers {\n    azurerm = {\n      source = \"hashicorp/azurerm\"\n      version = \"~> 4.0\"\n    }\n  }\n}\n"),
        "aws" => (
            "resource \"aws_vpc\" \"this\" {\n  cidr_block = var.cidr_block\n  enable_dns_support = true\n  enable_dns_hostnames = true\n  tags = merge(var.tags, { Name = var.name })\n}\n\nresource \"aws_subnet\" \"this\" {\n  vpc_id = aws_vpc.this.id\n  cidr_block = var.subnet_cidr\n  map_public_ip_on_launch = false\n  tags = merge(var.tags, { Name = \"${var.name}-private-1\" })\n}\n",
            "variable \"region\" {\n  description = \"AWS region.\"\n  type = string\n  nullable = false\n}\nvariable \"name\" {\n  description = \"VPC name.\"\n  type = string\n  nullable = false\n}\nvariable \"cidr_block\" {\n  description = \"VPC address range.\"\n  type = string\n  nullable = false\n}\nvariable \"subnet_cidr\" {\n  description = \"Private subnet address range.\"\n  type = string\n  nullable = false\n}\nvariable \"tags\" {\n  description = \"Ownership and environment tags.\"\n  type = map(string)\n  default = {}\n}\n",
            "output \"network_id\" {\n  description = \"AWS VPC ID.\"\n  value = aws_vpc.this.id\n}\noutput \"subnet_ids\" {\n  description = \"AWS subnet IDs.\"\n  value = [aws_subnet.this.id]\n}\n",
            "terraform {\n  required_providers {\n    aws = {\n      source = \"hashicorp/aws\"\n      version = \"~> 6.0\"\n    }\n  }\n}\n"),
        _ => (
            "resource \"google_compute_network\" \"this\" {\n  name = var.name\n  auto_create_subnetworks = false\n}\n\nresource \"google_compute_subnetwork\" \"this\" {\n  name = \"${var.name}-private-1\"\n  ip_cidr_range = var.subnet_cidr\n  region = var.region\n  network = google_compute_network.this.id\n  private_ip_google_access = true\n}\n",
            "variable \"project_id\" {\n  description = \"Existing Google Cloud project ID.\"\n  type = string\n  nullable = false\n}\nvariable \"region\" {\n  description = \"Google Cloud region.\"\n  type = string\n  nullable = false\n}\nvariable \"name\" {\n  description = \"VPC name.\"\n  type = string\n  nullable = false\n}\nvariable \"subnet_cidr\" {\n  description = \"Private subnet range.\"\n  type = string\n  nullable = false\n}\n",
            "output \"network_id\" {\n  description = \"Google Cloud VPC self link.\"\n  value = google_compute_network.this.id\n}\noutput \"subnet_ids\" {\n  description = \"Google Cloud subnet self links.\"\n  value = [google_compute_subnetwork.this.id]\n}\n",
            "terraform {\n  required_providers {\n    google = {\n      source = \"hashicorp/google\"\n      version = \"~> 7.0\"\n    }\n  }\n}\n")
    };

    private static string Versions(string provider)
    {
        var backendType = provider switch { "azure" => "azurerm", "aws" => "s3", _ => "gcs" };
        var required = provider switch { "azure" => "azurerm", "aws" => "aws", _ => "google" };
        var source = provider switch { "azure" => "hashicorp/azurerm", "aws" => "hashicorp/aws", _ => "hashicorp/google" };
        var version = provider switch { "azure" => "~> 4.0", "aws" => "~> 6.0", _ => "~> 7.0" };
        return $"terraform {{\n  required_version = \">= 1.10.0, < 2.0.0\"\n  required_providers {{\n    {required} = {{\n      source = \"{source}\"\n      version = \"{version}\"\n    }}\n  }}\n  backend \"{backendType}\" {{}}\n}}\n";
    }

    private static string ProviderConfig(string provider) => provider switch
    {
        "azure" => "provider \"azurerm\" {\n  features {}\n}\n",
        "aws" => "provider \"aws\" {\n  region = var.region\n}\n",
        _ => "provider \"google\" {\n  project = var.project_id\n  region = var.region\n}\n"
    };

    private static string BackendFiles(string provider, string projectName, string environment) => provider switch
    {
        "azure" => $"resource_group_name = \"REPLACE_WITH_STATE_RESOURCE_GROUP\"\nstorage_account_name = \"REPLACE_WITH_STATE_STORAGE_ACCOUNT\"\ncontainer_name = \"REPLACE_WITH_STATE_CONTAINER\"\nkey = \"{projectName}/{environment}/network.tfstate\"\nuse_oidc = true\nuse_azuread_auth = true\n",
        "aws" => $"bucket = \"REPLACE_WITH_STATE_BUCKET\"\nkey = \"{projectName}/{environment}/network.tfstate\"\nregion = \"REPLACE_WITH_STATE_BUCKET_REGION\"\nencrypt = true\nuse_lockfile = true\n",
        _ => $"bucket = \"REPLACE_WITH_VERSIONED_STATE_BUCKET\"\nprefix = \"{projectName}/{environment}/network\"\n"
    };

    private static string Readme(string provider, string environment, string projectName) => $"# {projectName} · {provider} · {environment}\n\nThis package contains generated network-baseline Terraform and a remote-backend configuration example. Generation does not create cloud resources, state storage, or credentials. Terraform CLI validation, plan, apply, and destroy were not run by the platform.\n\n## Before use\n\n1. Review every generated file and replace the placeholders in `backend.hcl.example` and `terraform.tfvars.example`. Do not add credentials to these files.\n2. Create and protect the remote state backend separately; enable encryption, versioning, least-privilege access, and provider-supported locking.\n3. Configure short-lived OIDC or workload identity outside this package.\n4. Run `terraform fmt -check -recursive`, `terraform init -backend=false`, and `terraform validate` in an isolated review environment.\n5. Generate a plan through a protected process and obtain environment approval before any apply.\n\nThe AWS S3 backend uses native lockfiles (`use_lockfile = true`) and requires Terraform 1.10 or newer. Azure uses Entra ID/OIDC configuration. GCS provides backend locking; enable bucket object versioning during bootstrap.\n";

    private static byte[] CreateDeterministicZip(IReadOnlyDictionary<string, string> files)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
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

    private static partial Regex ProjectNameRegex() => new("^[a-z][a-z0-9-]{1,38}[a-z0-9]$", RegexOptions.CultureInvariant);
}
