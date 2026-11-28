using System.Text.Json;

namespace EngineeringProducts.Api.ProductFactory.Application;

public sealed record PublicIssueReference(
    string ExternalId,
    string Url,
    string Title,
    string Summary,
    string Repository,
    DateTimeOffset? CreatedAtUtc);

public interface IPublicIssueResearchSource
{
    Task<IReadOnlyList<PublicIssueReference>> SearchAsync(string query, int limit, CancellationToken cancellationToken);
}

/// <summary>Read-only adapter for public GitHub issue search. It never executes source content.</summary>
public sealed class GitHubIssueResearchSource(HttpClient client) : IPublicIssueResearchSource
{
    private const int MaximumResponseBytes = 2 * 1024 * 1024;

    public async Task<IReadOnlyList<PublicIssueReference>> SearchAsync(
        string query,
        int limit,
        CancellationToken cancellationToken)
    {
        if (limit is < 1 or > 20)
            throw new ArgumentOutOfRangeException(nameof(limit));

        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://api.github.com/search/issues?q={Uri.EscapeDataString(query)}&sort=created&order=desc&per_page={limit}");
        request.Headers.TryAddWithoutValidation("User-Agent", "Engineering-Products-Platform-Research/1.0");
        request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new PublicResearchException(response.StatusCode == System.Net.HttpStatusCode.Forbidden
                ? "source_rate_limited"
                : "source_unavailable");

        if (response.Content.Headers.ContentLength is > MaximumResponseBytes)
            throw new PublicResearchException("source_response_too_large");

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken);
            if (read == 0) break;
            if (buffer.Length + read > MaximumResponseBytes)
                throw new PublicResearchException("source_response_too_large");
            buffer.Write(chunk, 0, read);
        }

        using var document = JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 32 });
        if (!document.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            throw new PublicResearchException("source_response_invalid");

        var results = new List<PublicIssueReference>();
        foreach (var item in items.EnumerateArray().Take(limit))
        {
            if (!TryString(item, "id", out var id) || !TryString(item, "html_url", out var url) ||
                !TryString(item, "title", out var title) || !TryString(item, "repository_url", out var repositoryUrl))
                continue;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var issueUri) || issueUri.Scheme != Uri.UriSchemeHttps ||
                issueUri.Host != "github.com" || !issueUri.AbsolutePath.Contains("/issues/", StringComparison.Ordinal))
                continue;
            if (!Uri.TryCreate(repositoryUrl, UriKind.Absolute, out var repoUri) || repoUri.Host != "api.github.com")
                continue;

            var repoSegments = repoUri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (repoSegments.Length != 3 || repoSegments[0] != "repos") continue;

            var summary = TryString(item, "body", out var body)
                ? body.Replace("\0", string.Empty, StringComparison.Ordinal).Trim()
                : string.Empty;
            if (summary.Length > 1200) summary = summary[..1200];
            DateTimeOffset? created = null;
            if (TryString(item, "created_at", out var createdText) && DateTimeOffset.TryParse(createdText, out var parsed))
                created = parsed.ToUniversalTime();

            results.Add(new PublicIssueReference(id, issueUri.ToString(), title.Trim()[..Math.Min(title.Trim().Length, 300)],
                summary, $"{repoSegments[1]}/{repoSegments[2]}", created));
        }
        return results;
    }

    private static bool TryString(JsonElement element, string name, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(name, out var property)) return false;
        value = property.ValueKind switch
        {
            JsonValueKind.String => property.GetString() ?? string.Empty,
            JsonValueKind.Number => property.GetRawText(),
            _ => string.Empty
        };
        return value.Length > 0;
    }
}

public sealed class PublicResearchException(string code) : Exception(code)
{
    public string Code { get; } = code;
}
