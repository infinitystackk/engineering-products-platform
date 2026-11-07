using System.Text.Json;

namespace EngineeringProducts.Api.DevOps;

public sealed record PipelinePlanValidationResult(bool IsValid, IReadOnlyList<string> Errors);

/// <summary>
/// Validates platform-neutral delivery plans. It validates declarations only and never runs pipelines.
/// </summary>
public static class PipelinePlanValidator
{
    private static readonly HashSet<string> RootFields =
        ["schemaVersion", "pipelineId", "provider", "environments", "stages"];
    private static readonly HashSet<string> Providers = ["github-actions", "azure-devops"];
    private static readonly HashSet<string> Environments = ["dev", "test", "staging", "production"];
    private static readonly HashSet<string> StageTypes = ["validate", "build", "test", "package", "scan", "deploy"];
    private static readonly HashSet<string> CredentialModes = ["oidc", "managed-identity", "workload-identity"];

    private static readonly string[] StageOrder = ["validate", "build", "test", "scan", "package", "deploy"];
    private static readonly string[] EnvironmentOrder = ["dev", "test", "staging", "production"];

    public static PipelinePlanValidationResult Validate(string json)
    {
        var errors = new List<string>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (JsonException exception)
        {
            return new(false, [$"Pipeline plan JSON is invalid: {exception.Message}"]);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new(false, ["Pipeline plan must be a JSON object."]);

            RejectUnknown(root, RootFields, "$", errors);
            RequireString(root, "schemaVersion", "$", errors, value => value == "1.0", "must equal 1.0");
            RequireString(root, "pipelineId", "$", errors,
                value => value.Length is >= 3 and <= 80 && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'),
                "must be a 3-80 character alphanumeric kebab-case identifier");

            RequireString(root, "provider", "$", errors, Providers.Contains, "is not supported");

            var environmentNames = ValidateEnvironments(root, errors);
            ValidateStages(root, environmentNames, errors);
        }

        return new(errors.Count == 0, errors);
    }

    private static HashSet<string> ValidateEnvironments(JsonElement root, List<string> errors)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (!root.TryGetProperty("environments", out var environments) ||
            environments.ValueKind != JsonValueKind.Array || environments.GetArrayLength() == 0)
        {
            errors.Add("$.environments must be a non-empty array.");
            return result;
        }

        var previous = -1;
        var index = 0;
        foreach (var environment in environments.EnumerateArray())
        {
            var path = $"$.environments[{index++}]";
            if (environment.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{path} must be an object.");
                continue;
            }

            RejectUnknown(environment, ["name", "approvalRequired", "credentialMode"], path, errors);
            var name = ReadString(environment, "name", path, errors);
            if (name is not null)
            {
                if (!Environments.Contains(name))
                    errors.Add($"{path}.name is not supported.");
                if (!result.Add(name))
                    errors.Add($"{path}.name must be unique.");

                var order = Array.IndexOf(EnvironmentOrder, name);
                if (order >= 0 && order <= previous)
                    errors.Add("$.environments must follow dev, test, staging, production promotion order.");
                if (order >= 0) previous = order;
            }

            if (!environment.TryGetProperty("approvalRequired", out var approval) ||
                approval.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                errors.Add($"{path}.approvalRequired must be a boolean.");

            var credentialMode = ReadString(environment, "credentialMode", path, errors);
            if (credentialMode is not null && !CredentialModes.Contains(credentialMode))
                errors.Add($"{path}.credentialMode must use federated workload identity.");

            if (name == "production")
            {
                if (!environment.TryGetProperty("approvalRequired", out approval) || approval.ValueKind != JsonValueKind.True)
                    errors.Add("Production deployment must require an approval gate.");
                if (credentialMode is not null && !CredentialModes.Contains(credentialMode))
                    errors.Add("Production deployment must use federated workload identity.");
            }
        }

        return result;
    }

    private static void ValidateStages(JsonElement root, HashSet<string> environments, List<string> errors)
    {
        if (!root.TryGetProperty("stages", out var stages) ||
            stages.ValueKind != JsonValueKind.Array || stages.GetArrayLength() == 0)
        {
            errors.Add("$.stages must be a non-empty array.");
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var lastOrder = -1;
        var index = 0;
        foreach (var stage in stages.EnumerateArray())
        {
            var path = $"$.stages[{index++}]";
            if (stage.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{path} must be an object.");
                continue;
            }

            RejectUnknown(stage, ["name", "type", "environment", "enabled"], path, errors);
            var name = ReadString(stage, "name", path, errors);
            if (name is not null && !seen.Add(name))
                errors.Add($"{path}.name must be unique.");

            var type = ReadString(stage, "type", path, errors);
            if (type is not null)
            {
                if (!StageTypes.Contains(type))
                    errors.Add($"{path}.type is not allowlisted.");
                var order = Array.IndexOf(StageOrder, type);
                if (order >= 0 && order < lastOrder)
                    errors.Add("$.stages must follow validate, build, test, scan, package, deploy order.");
                if (order >= 0) lastOrder = order;
            }

            if (!stage.TryGetProperty("enabled", out var enabled) ||
                enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                errors.Add($"{path}.enabled must be a boolean.");

            if (type == "deploy" && enabled.ValueKind == JsonValueKind.True &&
                !stage.TryGetProperty("environment", out _))
                errors.Add($"{path}.environment is required for enabled deploy stages.");

            if (stage.TryGetProperty("environment", out var environment))
            {
                if (environment.ValueKind != JsonValueKind.String ||
                    environment.GetString() is not { } target || !environments.Contains(target))
                    errors.Add($"{path}.environment must reference a declared environment.");
                else if (type != "deploy")
                    errors.Add($"{path}.environment is only valid for deploy stages.");
            }
        }

        if (!stages.EnumerateArray().Any(stage =>
            stage.ValueKind == JsonValueKind.Object &&
            stage.TryGetProperty("type", out var type) &&
            type.ValueKind == JsonValueKind.String && type.GetString() == "validate"))
            errors.Add("A validate stage is required.");
    }

    private static void RejectUnknown(JsonElement element, HashSet<string> allowed, string path, List<string> errors)
    {
        foreach (var property in element.EnumerateObject())
            if (!allowed.Contains(property.Name))
                errors.Add($"{path}.{property.Name} is not supported. Inline scripts and secret values are not accepted.");
    }

    private static void RequireString(JsonElement element, string property, string path, List<string> errors,
        Func<string, bool> predicate, string requirement)
    {
        var value = ReadString(element, property, path, errors);
        if (value is not null && !predicate(value))
            errors.Add($"{path}.{property} {requirement}.");
    }

    private static string? ReadString(JsonElement element, string property, string path, List<string> errors)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String)
        {
            errors.Add($"{path}.{property} must be a string.");
            return null;
        }
        return value.GetString();
    }
}
