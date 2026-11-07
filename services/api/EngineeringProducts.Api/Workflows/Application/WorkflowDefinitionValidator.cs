using System.Text.Json;

namespace EngineeringProducts.Api.Workflows.Application;

public sealed record WorkflowValidationResult(bool IsValid, IReadOnlyList<string> Errors);

public static class WorkflowDefinitionValidator
{
    public static WorkflowValidationResult Validate(string json)
    {
        var errors = new List<string>();
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new(false, ["Workflow definition must be a JSON object."]);
            if (!root.TryGetProperty("schemaVersion", out var schema) ||
                schema.ValueKind != JsonValueKind.String || schema.GetString() != "1.0")
                errors.Add("schemaVersion must be 1.0.");
            if (!root.TryGetProperty("steps", out var steps) ||
                steps.ValueKind != JsonValueKind.Array || steps.GetArrayLength() is < 1 or > 20)
                errors.Add("steps must contain between 1 and 20 supported steps.");
            else
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var step in steps.EnumerateArray())
                {
                    if (step.ValueKind != JsonValueKind.Object)
                    {
                        errors.Add("Every workflow step must be an object.");
                        continue;
                    }
                    var id = ReadString(step, "id");
                    var type = ReadString(step, "type");
                    var title = ReadString(step, "title");
                    var message = ReadString(step, "message");
                    if (string.IsNullOrWhiteSpace(id) || id.Length > 64 || !ids.Add(id))
                        errors.Add("Every workflow step needs a unique id (1-64 characters).");
                    if (type != "notification.create")
                        errors.Add($"Workflow step '{id ?? "(unknown)"}' uses an unsupported type.");
                    if (string.IsNullOrWhiteSpace(title) || title.Length > 120)
                        errors.Add($"Workflow step '{id ?? "(unknown)"}' needs a title (1-120 characters).");
                    if (string.IsNullOrWhiteSpace(message) || message.Length > 2000)
                        errors.Add($"Workflow step '{id ?? "(unknown)"}' needs a message (1-2000 characters).");
                }
            }
        }
        catch (JsonException)
        {
            errors.Add("Workflow definition is not valid JSON.");
        }
        return new(errors.Count == 0, errors);
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}