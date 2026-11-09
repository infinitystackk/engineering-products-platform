using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace EngineeringProducts.Api.DataOps.Application;
public sealed record DataOpsPipelineValidationResult(bool IsValid, IReadOnlyList<string> Errors, string Provider, string PipelineType);
public static class DataOpsPipelineDefinitionValidator
{
    private static readonly HashSet<string> Providers = ["azure", "aws", "gcp"];
    private static readonly HashSet<string> Connectors = ["postgres", "azure-postgresql", "aws-rds-postgresql", "gcp-cloudsql-postgresql"];
    private static readonly HashSet<string> Transformations = ["sql"];
    private static readonly HashSet<string> QualityRules = ["not-null", "unique", "accepted-values", "range", "freshness", "row-count"];
    public static DataOpsPipelineValidationResult Validate(string json)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(json) || Encoding.UTF8.GetByteCount(json) > 64 * 1024)
            return new(false, ["Pipeline definition is required and must be at most 64 KiB."], "", "");
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 24 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new(false, ["Pipeline definition must be a JSON object."], "", "");
            if (ReadString(root, "schemaVersion") != "1.0") errors.Add("schemaVersion must be '1.0'.");
            var provider = (ReadString(root, "provider") ?? "").ToLowerInvariant();
            if (!Providers.Contains(provider)) errors.Add("provider must be azure, aws or gcp.");
            var pipelineType = (ReadString(root, "pipelineType") ?? "").ToLowerInvariant();
            if (pipelineType != "batch") errors.Add("Only batch pipelines are supported in the initial DataOps release.");
            ValidateConnector(root, "source", errors);
            ValidateConnector(root, "destination", errors);
            ValidateArray(root, "transformations", 1, errors, (item, index) =>
            {
                if (!Transformations.Contains((ReadString(item, "type") ?? "").ToLowerInvariant()))
                    errors.Add($"transformations[{index}].type must be sql for the current PostgreSQL execution adapter.");
                if (string.IsNullOrWhiteSpace(ReadString(item, "id"))) errors.Add($"transformations[{index}].id is required.");
                var query = ReadString(item, "query");
                if (string.IsNullOrWhiteSpace(query) || query.Length > 10000 || query.Contains(';') ||
                    !Regex.IsMatch(query, @"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    errors.Add($"transformations[{index}].query must be a single read-only SELECT or WITH query of at most 10,000 characters.");
            });
            ValidateArray(root, "qualityRules", 100, errors, (item, index) =>
            {
                if (!QualityRules.Contains((ReadString(item, "type") ?? "").ToLowerInvariant()))
                    errors.Add($"qualityRules[{index}].type must be one of: {string.Join(", ", QualityRules)}.");
                if (string.IsNullOrWhiteSpace(ReadString(item, "id"))) errors.Add($"qualityRules[{index}].id is required.");
            });
            RejectInlineCredentials(root, "$", errors);
            return new(errors.Count == 0, errors, provider, pipelineType);
        }
        catch (JsonException) { return new(false, ["Pipeline definition must contain valid JSON."], "", ""); }
    }
    public static IReadOnlyList<string> GetSecretReferences(string json)
    {
        using var document = JsonDocument.Parse(json);
        return new[] { "source", "destination" }
            .Select(name => document.RootElement.GetProperty(name).GetProperty("secretRef").GetString()!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    public static string Sha256(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    private static void ValidateConnector(JsonElement root, string name, List<string> errors)
    {
        if (!root.TryGetProperty(name, out var connector) || connector.ValueKind != JsonValueKind.Object)
        { errors.Add($"{name} must be an object."); return; }
        var connectorName = (ReadString(connector, "connector") ?? "").ToLowerInvariant();
        if (!Connectors.Contains(connectorName))
            errors.Add($"{name}.connector must be one of: {string.Join(", ", Connectors)}.");
        if (string.IsNullOrWhiteSpace(ReadString(connector, "dataset"))) errors.Add($"{name}.dataset is required.");
        if (string.IsNullOrWhiteSpace(ReadString(connector, "secretRef")))
            errors.Add($"{name}.secretRef must reference a platform-managed secret; credentials must not be embedded.");
    }
    private static void ValidateArray(JsonElement root, string name, int maximum, List<string> errors, Action<JsonElement, int> validate)
    {
        if (!root.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array)
        { errors.Add($"{name} must be an array."); return; }
        if (array.GetArrayLength() > maximum) { errors.Add($"{name} may contain at most {maximum} entries."); return; }
        var index = 0;
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) errors.Add($"{name}[{index}] must be an object.");
            else validate(item, index);
            index++;
        }
    }
    private static void RejectInlineCredentials(JsonElement value, string path, List<string> errors)
    {
        if (value.ValueKind == JsonValueKind.Object)
        foreach (var property in value.EnumerateObject())
        {
            var key = property.Name.Replace("_", "").Replace("-", "").ToLowerInvariant();
            if (key is "password" or "clientsecret" or "accesskey" or "secretkey" or "apikey" or "authorization" or "bearertoken" or "accesstoken" or "refreshtoken" or "privatekey" or "connectionstring")
                errors.Add($"{path}.{property.Name} is not allowed; use a platform secret reference.");
            RejectInlineCredentials(property.Value, $"{path}.{property.Name}", errors);
        }
        else if (value.ValueKind == JsonValueKind.Array)
        { var i = 0; foreach (var item in value.EnumerateArray()) RejectInlineCredentials(item, $"{path}[{i++}]", errors); }
    }
    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
