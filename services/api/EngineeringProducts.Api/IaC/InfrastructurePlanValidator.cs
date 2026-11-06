using System.Text.Json;

namespace EngineeringProducts.Api.IaC;

public sealed record InfrastructurePlanValidationResult(bool IsValid, IReadOnlyList<string> Errors);

/// <summary>
/// Validates an infrastructure deployment declaration. It never invokes Terraform or a cloud API.
/// </summary>
public static class InfrastructurePlanValidator
{
    private static readonly HashSet<string> RootFields =
        ["schemaVersion", "planId", "provider", "environment", "moduleId", "state", "identityMode", "approvalRequired", "resourceTypes"];
    private static readonly HashSet<string> Providers = ["azure", "aws", "gcp"];
    private static readonly HashSet<string> Environments = ["dev", "test", "staging", "production"];
    private static readonly HashSet<string> Modules = ["network-baseline", "container-platform", "managed-postgres", "object-storage", "observability-baseline"];
    private static readonly HashSet<string> IdentityModes = ["oidc", "managed-identity", "workload-identity"];
    private static readonly HashSet<string> ResourceTypes =
        ["network", "kubernetes", "postgresql", "object-storage", "container-registry", "monitoring"];

    public static InfrastructurePlanValidationResult Validate(string json)
    {
        var errors = new List<string>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 12 });
        }
        catch (JsonException exception)
        {
            return new(false, [$"Infrastructure plan JSON is invalid: {exception.Message}"]);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new(false, ["Infrastructure plan must be a JSON object."]);

            foreach (var property in root.EnumerateObject())
                if (!RootFields.Contains(property.Name))
                    errors.Add($"$.{property.Name} is not supported. Credentials, arbitrary commands and inline provider configuration are prohibited.");

            Require(root, "schemaVersion", value => value == "1.0", "must equal 1.0", errors);
            Require(root, "planId", value => value.Length is >= 3 and <= 80 &&
                value.All(character => char.IsAsciiLetterOrDigit(character) || character == '-'),
                "must be a 3-80 character alphanumeric kebab-case identifier", errors);
            var provider = Require(root, "provider", Providers.Contains, "is not an allowlisted cloud provider", errors);
            var environment = Require(root, "environment", Environments.Contains, "is not a supported environment", errors);
            Require(root, "moduleId", Modules.Contains, "is not an allowlisted platform module", errors);
            var identity = Require(root, "identityMode", IdentityModes.Contains,
                "must use federated or managed workload identity", errors);

            if (!root.TryGetProperty("approvalRequired", out var approval) ||
                approval.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                errors.Add("$.approvalRequired must be a boolean.");
            if (environment == "production" &&
                (!root.TryGetProperty("approvalRequired", out approval) || approval.ValueKind != JsonValueKind.True))
                errors.Add("Production infrastructure changes require an approval gate.");

            if (environment == "production" && identity is not ("oidc" or "managed-identity" or "workload-identity"))
                errors.Add("Production infrastructure changes require federated workload identity.");

            if (!root.TryGetProperty("state", out var state) || state.ValueKind != JsonValueKind.Object)
                errors.Add("$.state must declare a remote state configuration.");
            else
            {
                foreach (var property in state.EnumerateObject())
                    if (property.Name is not ("backend" or "encryptionEnabled" or "lockingEnabled" or "key"))
                        errors.Add($"$.state.{property.Name} is not supported. State credentials must never be embedded.");
                if (!state.TryGetProperty("backend", out var backend) ||
                    backend.ValueKind != JsonValueKind.String || backend.GetString() != "remote")
                    errors.Add("$.state.backend must be remote.");
                if (!state.TryGetProperty("encryptionEnabled", out var encryption) || encryption.ValueKind != JsonValueKind.True)
                    errors.Add("$.state.encryptionEnabled must be true.");
                if (!state.TryGetProperty("lockingEnabled", out var locking) || locking.ValueKind != JsonValueKind.True)
                    errors.Add("$.state.lockingEnabled must be true.");
                if (!state.TryGetProperty("key", out var key) || key.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(key.GetString()) || key.GetString()!.Length > 160 ||
                    key.GetString()!.Contains("..", StringComparison.Ordinal) || key.GetString()!.StartsWith("/", StringComparison.Ordinal))
                    errors.Add("$.state.key must be a bounded relative environment-specific state key.");
            }

            if (!root.TryGetProperty("resourceTypes", out var resources) ||
                resources.ValueKind != JsonValueKind.Array || resources.GetArrayLength() == 0)
                errors.Add("$.resourceTypes must be a non-empty array of allowlisted capabilities.");
            else
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var resource in resources.EnumerateArray())
                {
                    if (resource.ValueKind != JsonValueKind.String || resource.GetString() is not { } name ||
                        !ResourceTypes.Contains(name))
                        errors.Add("$.resourceTypes contains an unsupported capability.");
                    else if (!seen.Add(name))
                        errors.Add($"$.resourceTypes contains duplicate capability '{name}'.");
                }
            }
        }

        return new(errors.Count == 0, errors);
    }

    private static string? Require(JsonElement root, string property, Func<string, bool> predicate,
        string requirement, List<string> errors)
    {
        if (!root.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String)
        {
            errors.Add($"$.{property} must be a string.");
            return null;
        }

        var text = value.GetString()!;
        if (!predicate(text))
            errors.Add($"$.{property} {requirement}.");
        return text;
    }
}
