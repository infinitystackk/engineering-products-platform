using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace EngineeringProducts.Api.Kubernetes.Application;

public sealed record KubernetesVersion(string GitVersion, string Platform);
public sealed record KubernetesNamespace(string Name, string Status);
public sealed record KubernetesNode(string Name, bool Ready, string KubeletVersion);
public sealed record KubernetesPod(string Namespace, string Name, string Phase);
public sealed record KubernetesDeployment(string Namespace, string Name, int Replicas, int ReadyReplicas);
public sealed record KubernetesInventory(
    KubernetesVersion Version,
    IReadOnlyList<KubernetesNamespace> Namespaces,
    IReadOnlyList<KubernetesNode> Nodes,
    IReadOnlyList<KubernetesPod> Pods,
    IReadOnlyList<KubernetesDeployment> Deployments,
    DateTimeOffset CapturedAtUtc);

public interface IKubernetesApiClient
{
    bool IsEndpointAllowed(Uri endpoint);
    Task<KubernetesVersion> TestConnectionAsync(Uri endpoint, string bearerToken, CancellationToken token);
    Task<KubernetesInventory> GetInventoryAsync(Uri endpoint, string bearerToken, CancellationToken token);
}

public sealed class KubernetesApiException(HttpStatusCode statusCode) : Exception("The Kubernetes API request failed.")
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}

/// <summary>
/// Read-only Kubernetes REST adapter. TLS validation remains enabled and redirects are disabled
/// by the registered HttpClient. Outbound hosts must be explicitly allowlisted by the operator.
/// </summary>
public sealed class KubernetesApiClient(HttpClient http, IConfiguration configuration) : IKubernetesApiClient
{
    private const int MaxResponseBytes = 2 * 1024 * 1024;
    private const int MaxItems = 500;
    private readonly HashSet<string> _allowedHosts = configuration
        .GetSection("Kubernetes:AllowedHosts").Get<string[]>()?
        .Where(x => !string.IsNullOrWhiteSpace(x))
        .Select(x => x.Trim().TrimEnd('.'))
        .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];

    public bool IsEndpointAllowed(Uri endpoint) =>
        endpoint.IsAbsoluteUri &&
        endpoint.Scheme == Uri.UriSchemeHttps &&
        string.IsNullOrEmpty(endpoint.UserInfo) &&
        string.IsNullOrEmpty(endpoint.Query) &&
        string.IsNullOrEmpty(endpoint.Fragment) &&
        (endpoint.AbsolutePath is "/" or "") &&
        (endpoint.Port is 443 or 6443) &&
        _allowedHosts.Contains(endpoint.IdnHost.TrimEnd('.'));

    public async Task<KubernetesVersion> TestConnectionAsync(Uri endpoint, string bearerToken, CancellationToken token)
    {
        using var document = await GetJsonAsync(endpoint, "/version", bearerToken, token);
        var root = document.RootElement;
        return new KubernetesVersion(
            ReadString(root, "gitVersion") ?? "unknown",
            ReadString(root, "platform") ?? "unknown");
    }

    public async Task<KubernetesInventory> GetInventoryAsync(Uri endpoint, string bearerToken, CancellationToken token)
    {
        var version = await TestConnectionAsync(endpoint, bearerToken, token);
        using var namespaces = await GetJsonAsync(endpoint, "/api/v1/namespaces", bearerToken, token);
        using var nodes = await GetJsonAsync(endpoint, "/api/v1/nodes", bearerToken, token);
        using var pods = await GetJsonAsync(endpoint, "/api/v1/pods", bearerToken, token);
        using var deployments = await GetJsonAsync(endpoint, "/apis/apps/v1/deployments", bearerToken, token);

        var namespaceRows = Items(namespaces.RootElement).Take(MaxItems)
            .Select(x => new KubernetesNamespace(
                MetadataName(x),
                ReadNestedString(x, "status", "phase") ?? "Unknown"))
            .Where(x => x.Name.Length > 0).ToArray();

        var nodeRows = Items(nodes.RootElement).Take(MaxItems).Select(x =>
        {
            IEnumerable<JsonElement> conditions = Enumerable.Empty<JsonElement>();
            if (x.TryGetProperty("status", out var status) &&
                status.TryGetProperty("conditions", out var conditionArray) &&
                conditionArray.ValueKind == JsonValueKind.Array)
                conditions = conditionArray.EnumerateArray().ToArray();
            var ready = conditions.Any(c =>
                ReadString(c, "type") == "Ready" && ReadString(c, "status") == "True");
            return new KubernetesNode(
                MetadataName(x), ready,
                ReadNestedString(x, "status", "nodeInfo", "kubeletVersion") ?? "unknown");
        }).Where(x => x.Name.Length > 0).ToArray();

        var podRows = Items(pods.RootElement).Take(MaxItems).Select(x =>
            new KubernetesPod(
                ReadNestedString(x, "metadata", "namespace") ?? "default",
                MetadataName(x),
                ReadNestedString(x, "status", "phase") ?? "Unknown"))
            .Where(x => x.Name.Length > 0).ToArray();

        var deploymentRows = Items(deployments.RootElement).Take(MaxItems).Select(x =>
        {
            var replicas = ReadNestedInt(x, "spec", "replicas") ?? 0;
            var ready = ReadNestedInt(x, "status", "readyReplicas") ?? 0;
            return new KubernetesDeployment(
                ReadNestedString(x, "metadata", "namespace") ?? "default",
                MetadataName(x), replicas, ready);
        }).Where(x => x.Name.Length > 0).ToArray();

        return new KubernetesInventory(version, namespaceRows, nodeRows, podRows, deploymentRows, DateTimeOffset.UtcNow);
    }

    private async Task<JsonDocument> GetJsonAsync(Uri endpoint, string path, string bearerToken, CancellationToken token)
    {
        if (!IsEndpointAllowed(endpoint))
            throw new InvalidOperationException("The Kubernetes endpoint host is not allowlisted.");

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (!response.IsSuccessStatusCode)
            throw new KubernetesApiException(response.StatusCode);
        if (response.Content.Headers.ContentLength is > MaxResponseBytes)
            throw new InvalidOperationException("The Kubernetes API response exceeded the configured size limit.");

        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk.AsMemory(), token);
            if (read == 0) break;
            if (buffer.Length + read > MaxResponseBytes)
                throw new InvalidOperationException("The Kubernetes API response exceeded the configured size limit.");
            buffer.Write(chunk, 0, read);
        }
        return JsonDocument.Parse(buffer.ToArray());
    }

    private static IEnumerable<JsonElement> Items(JsonElement root) =>
        root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().ToArray()
            : [];

    private static string MetadataName(JsonElement item) => ReadNestedString(item, "metadata", "name") ?? "";
    private static string? ReadNestedString(JsonElement element, params string[] path)
    {
        foreach (var part in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(part, out var child))
                return null;
            element = child;
        }
        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }

    private static int? ReadNestedInt(JsonElement element, params string[] path)
    {
        foreach (var part in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(part, out var child))
                return null;
            element = child;
        }
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var value) ? value : null;
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
