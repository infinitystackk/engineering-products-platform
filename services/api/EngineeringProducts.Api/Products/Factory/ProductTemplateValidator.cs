using System.Text.Json;
using System.Text.RegularExpressions;

namespace EngineeringProducts.Api.Products.Factory;

public sealed record ProductTemplateValidationResult(bool IsValid, IReadOnlyList<string> Errors);

/// <summary>
/// Validates declarative product templates. The validator intentionally accepts only
/// allowlisted tool/operation pairs; it never interprets or executes template arguments.
/// </summary>
public static partial class ProductTemplateValidator
{
    private static readonly Regex SlugPattern = SlugRegex();
    private static readonly Regex VersionPattern = VersionRegex();
    private static readonly Regex ParameterNamePattern = ParameterNameRegex();
    private static readonly Regex OutputPathPattern = OutputPathRegex();

    private static readonly HashSet<string> RootProperties =
    [
        "schemaVersion", "templateId", "templateVersion", "name", "description",
        "parameters", "buildSteps", "outputs"
    ];

    private static readonly HashSet<string> AllowedTools = ["dotnet", "npm", "terraform", "helm", "archive"];

    private static readonly HashSet<(string Tool, string Operation)> AllowedOperations =
    [
        ("dotnet", "restore"), ("dotnet", "build"), ("dotnet", "test"),
        ("npm", "restore"), ("npm", "build"), ("npm", "test"),
        ("terraform", "validate"), ("helm", "validate"),
        ("archive", "validate"), ("archive", "package")
    ];

    public static ProductTemplateValidationResult Validate(string json)
    {
        var errors = new List<string>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            return new(false, [$"Template JSON is invalid: {exception.Message}"]);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new(false, ["Template root must be a JSON object."]);

            RejectUnknownProperties(root, RootProperties, "$", errors);
            RequireString(root, "schemaVersion", "$", errors, value => value == "1.0", "must equal 1.0");
            RequireString(root, "templateId", "$", errors, value => SlugPattern.IsMatch(value), "must be a lowercase slug");
            RequireString(root, "templateVersion", "$", errors, value => VersionPattern.IsMatch(value), "must be semantic version x.y.z");
            RequireString(root, "name", "$", errors, value => value.Length is >= 3 and <= 120, "must contain 3 to 120 characters");
            RequireString(root, "description", "$", errors, value => value.Length is >= 10 and <= 1000, "must contain 10 to 1000 characters");

            ValidateParameters(root, errors);
            ValidateBuildSteps(root, errors);
            ValidateOutputs(root, errors);
        }

        return new(errors.Count == 0, errors);
    }

    private static void ValidateParameters(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("parameters", out var parameters) || parameters.ValueKind != JsonValueKind.Array)
        {
            errors.Add("$.parameters must be an array.");
            return;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var parameter in parameters.EnumerateArray())
        {
            var path = $"$.parameters[{index++}]";
            if (parameter.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{path} must be an object.");
                continue;
            }

            RejectUnknownProperties(parameter, ["name", "type", "required", "default", "enum", "pattern", "minimum", "maximum"], path, errors);
            var name = ReadString(parameter, "name", path, errors);
            if (name is not null)
            {
                if (!ParameterNamePattern.IsMatch(name))
                    errors.Add($"{path}.name is invalid.");
                if (!names.Add(name))
                    errors.Add($"{path}.name must be unique.");
            }

            var type = ReadString(parameter, "type", path, errors);
            if (type is not null && type is not ("string" or "integer" or "boolean" or "enum"))
                errors.Add($"{path}.type is not supported.");

            if (!parameter.TryGetProperty("required", out var required) ||
                required.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                errors.Add($"{path}.required must be a boolean.");

            if (type == "enum")
            {
                if (!parameter.TryGetProperty("enum", out var values) ||
                    values.ValueKind != JsonValueKind.Array ||
                    values.GetArrayLength() == 0 ||
                    values.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString())))
                {
                    errors.Add($"{path}.enum must contain at least one non-empty string.");
                }
            }

            if (parameter.TryGetProperty("minimum", out var minimum) && !minimum.TryGetInt32(out _))
                errors.Add($"{path}.minimum must be an integer.");
            if (parameter.TryGetProperty("maximum", out var maximum) && !maximum.TryGetInt32(out _))
                errors.Add($"{path}.maximum must be an integer.");
        }
    }

    private static void ValidateBuildSteps(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("buildSteps", out var steps) ||
            steps.ValueKind != JsonValueKind.Array || steps.GetArrayLength() == 0)
        {
            errors.Add("$.buildSteps must contain at least one step.");
            return;
        }

        var index = 0;
        foreach (var step in steps.EnumerateArray())
        {
            var path = $"$.buildSteps[{index++}]";
            if (step.ValueKind != JsonValueKind.Object)
            {
                errors.Add($"{path} must be an object.");
                continue;
            }

            RejectUnknownProperties(step, ["tool", "operation", "arguments"], path, errors);
            var tool = ReadString(step, "tool", path, errors);
            var operation = ReadString(step, "operation", path, errors);

            if (tool is not null && !AllowedTools.Contains(tool))
                errors.Add($"{path}.tool is not allowlisted.");
            if (tool is not null && operation is not null &&
                !AllowedOperations.Contains((tool, operation)))
                errors.Add($"{path} tool/operation pair is not allowlisted.");

            if (!step.TryGetProperty("arguments", out var arguments) || arguments.ValueKind != JsonValueKind.Array)
            {
                errors.Add($"{path}.arguments must be an array of strings.");
                continue;
            }

            if (arguments.GetArrayLength() > 32)
                errors.Add($"{path}.arguments cannot contain more than 32 values.");

            foreach (var argument in arguments.EnumerateArray())
            {
                if (argument.ValueKind != JsonValueKind.String ||
                    argument.GetString() is not { Length: <= 256 } value ||
                    value.Any(char.IsControl))
                    errors.Add($"{path}.arguments entries must be strings of at most 256 printable characters.");
            }
        }
    }

    private static void ValidateOutputs(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("outputs", out var outputs))
            return;
        if (outputs.ValueKind != JsonValueKind.Array)
        {
            errors.Add("$.outputs must be an array.");
            return;
        }

        foreach (var output in outputs.EnumerateArray())
        {
            if (output.ValueKind != JsonValueKind.String ||
                output.GetString() is not { Length: > 0 and <= 256 } path ||
                !OutputPathPattern.IsMatch(path))
                errors.Add("$.outputs contains an unsafe or invalid relative path.");
        }
    }

    private static void RequireString(
        JsonElement element,
        string property,
        string path,
        List<string> errors,
        Func<string, bool> predicate,
        string requirement)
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

    private static void RejectUnknownProperties(JsonElement element, HashSet<string> allowed, string path, List<string> errors)
    {
        foreach (var property in element.EnumerateObject())
            if (!allowed.Contains(property.Name))
                errors.Add($"{path}.{property.Name} is not supported.");
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugRegex();

    [GeneratedRegex("^(0|[1-9]\\d*)\\.(0|[1-9]\\d*)\\.(0|[1-9]\\d*)$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionRegex();

    [GeneratedRegex("^[a-zA-Z][a-zA-Z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex ParameterNameRegex();

    [GeneratedRegex("^(?!/)(?!.*(?:^|/)\\.\\.(?:/|$))[a-zA-Z0-9_./-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex OutputPathRegex();
}
