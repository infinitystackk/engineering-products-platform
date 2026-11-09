using System.Text.Json;
using System.Text.RegularExpressions;

namespace EngineeringProducts.Api.MLOps.Application;

public static partial class MLOpsModelValidator
{
    private static readonly HashSet<string> Frameworks = ["pytorch", "tensorflow", "scikit-learn", "xgboost", "onnx", "custom"];
    private static readonly HashSet<string> Tasks = ["classification", "regression", "forecasting", "computer-vision", "nlp", "embedding", "other"];
    private static readonly HashSet<string> Formats = ["onnx", "pytorch", "tensorflow-savedmodel", "joblib", "safetensors", "xgboost-json", "custom"];
    private static readonly HashSet<string> ForbiddenMetadataKeys = ["password", "secret", "token", "credential", "apikey", "privatekey", "connectionstring"];

    public static (bool IsValid, string[] Errors, string Framework, string Task, string Format) Validate(
        string framework, string task, string format, string metadataJson)
    {
        var errors = new List<string>();
        framework = (framework ?? "").Trim().ToLowerInvariant();
        task = (task ?? "").Trim().ToLowerInvariant();
        format = (format ?? "").Trim().ToLowerInvariant();
        if (!Frameworks.Contains(framework)) errors.Add($"framework must be one of: {string.Join(", ", Frameworks)}.");
        if (!Tasks.Contains(task)) errors.Add($"task must be one of: {string.Join(", ", Tasks)}.");
        if (!Formats.Contains(format)) errors.Add($"modelFormat must be one of: {string.Join(", ", Formats)}.");
        var compatibleFormats = framework switch
        {
            "pytorch" => new[] { "pytorch", "safetensors", "onnx" },
            "tensorflow" => new[] { "tensorflow-savedmodel", "onnx" },
            "scikit-learn" => new[] { "joblib", "onnx" },
            "xgboost" => new[] { "xgboost-json", "onnx" },
            "onnx" => new[] { "onnx" },
            "custom" => new[] { "custom" },
            _ => Array.Empty<string>()
        };
        if (Formats.Contains(format) && !compatibleFormats.Contains(format, StringComparer.Ordinal))
            errors.Add($"modelFormat '{format}' is not compatible with framework '{framework}'.");
        if (string.IsNullOrWhiteSpace(metadataJson) || metadataJson.Length > 16 * 1024)
            errors.Add("metadataJson is required and must not exceed 16 KiB.");
        else
        {
            try
            {
                using var document = JsonDocument.Parse(metadataJson, new JsonDocumentOptions { MaxDepth = 6 });
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    errors.Add("metadataJson must be a JSON object.");
                else RejectSensitiveKeys(document.RootElement, "$", errors);
            }
            catch (JsonException) { errors.Add("metadataJson must contain valid JSON."); }
        }
        return (errors.Count == 0, errors.ToArray(), framework, task, format);
    }

    public static bool IsSha256(string? value) => value is not null && Sha256Pattern().IsMatch(value);

    private static void RejectSensitiveKeys(JsonElement element, string path, List<string> errors)
    {
        foreach (var property in element.EnumerateObject())
        {
            var key = Regex.Replace(property.Name, "[^a-zA-Z0-9]", "").ToLowerInvariant();
            if (ForbiddenMetadataKeys.Any(x => key.Contains(x, StringComparison.Ordinal)))
                errors.Add($"{path}.{property.Name} is not allowed to contain secret or credential material.");
            if (property.Value.ValueKind == JsonValueKind.Object)
                RejectSensitiveKeys(property.Value, $"{path}.{property.Name}", errors);
            else if (property.Value.ValueKind == JsonValueKind.Array)
            {
                var index = 0;
                foreach (var item in property.Value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object || item.ValueKind == JsonValueKind.Array)
                        RejectSensitiveKeys(item, $"{path}.{property.Name}[{index}]", errors);
                    index++;
                }
            }
        }
    }

    [GeneratedRegex("^[a-fA-F0-9]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Pattern();
}
