using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace EngineeringProducts.Api.Products.Application;

internal static class AzureBlobArtifactStorage
{
    private const string Prefix = "azureblob://";
    private static readonly ConcurrentDictionary<string, BlobServiceClient> Clients = new(StringComparer.Ordinal);

    internal static bool IsConfigured(IConfiguration configuration) =>
        string.Equals(configuration["ProductRegistry:StorageProvider"], "AzureBlob", StringComparison.OrdinalIgnoreCase);

    internal static bool IsLocation(string location) => location.StartsWith(Prefix, StringComparison.Ordinal);

    internal static string? Resolve(IConfiguration configuration, string[] parts)
    {
        var account = configuration["ProductRegistry:AzureBlobAccount"];
        if (account is null || !Regex.IsMatch(account, @"\A[a-z0-9]{3,24}\z")) return null;
        if (parts.Length < 2 || parts.Skip(1).Any(part =>
            !Regex.IsMatch(part, @"\A[a-zA-Z0-9][a-zA-Z0-9_.-]{0,127}\z"))) return null;

        var container = parts[0] switch
        {
            "owner-artifacts" when parts.Length == 4 => "quarantine",
            "validated-artifacts" when parts.Length == 2 => "quarantine",
            "delivery-products" => "published",
            _ => null
        };
        return container is null ? null : $"{Prefix}{account}/{container}/{string.Join('/', parts)}";
    }

    internal static Task UploadAsync(string location, Stream stream, string stage, CancellationToken token) =>
        UploadAsync(Client(location), stream, stage, token);

    internal static async Task UploadAsync(BlobClient client, Stream stream, string stage, CancellationToken token)
    {
        if (!stream.CanSeek) throw new IOException("Artifact input must be seekable for integrity verification.");
        var start = stream.Position;
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, token)).ToLowerInvariant();
        stream.Position = start;
        try
        {
            await client.UploadAsync(stream, new BlobUploadOptions
            {
                Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
                HttpHeaders = new BlobHttpHeaders { ContentType = "application/zip" },
                Metadata = new Dictionary<string, string> { ["sha256"] = hash, ["stage"] = stage },
            }, token);
        }
        catch (Exception exception) when (exception is RequestFailedException or AuthenticationFailedException)
        {
            throw new IOException("Private Azure artifact upload failed.", exception);
        }
    }

    internal static Task<Stream?> OpenReadAsync(string location, CancellationToken token) =>
        OpenReadAsync(Client(location), token);

    internal static async Task<Stream?> OpenReadAsync(BlobClient client, CancellationToken token)
    {
        try
        {
            return await client.OpenReadAsync(new BlobOpenReadOptions(allowModifications: false),
                cancellationToken: token);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return null;
        }
    }

    internal static async Task<Stream?> OpenVerifiedReadAsync(string location, string expectedSha256,
        CancellationToken token)
    {
        Stream? stream = null;
        try
        {
            var expected = Convert.FromHexString(expectedSha256);
            if (expected.Length != 32) return null;
            stream = await OpenReadAsync(location, token);
            if (stream is null) return null;
            var actual = await SHA256.HashDataAsync(stream, token);
            if (!CryptographicOperations.FixedTimeEquals(actual, expected)) return null;
            stream.Position = 0;
            var verified = stream;
            stream = null;
            return verified;
        }
        catch (Exception exception) when (exception is IOException or RequestFailedException or AuthenticationFailedException or FormatException)
        {
            return null;
        }
        finally
        {
            if (stream is not null) await stream.DisposeAsync();
        }
    }

    internal static async Task<IReadOnlyDictionary<string, string>?> MetadataAsync(string location, CancellationToken token)
    {
        try
        {
            var properties = (await Client(location).GetPropertiesAsync(cancellationToken: token)).Value;
            return new Dictionary<string, string>(properties.Metadata, StringComparer.OrdinalIgnoreCase)
            {
                ["content-length"] = properties.ContentLength.ToString(CultureInfo.InvariantCulture),
                ["content-type"] = properties.ContentType,
            };
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return null;
        }
    }

    internal static async Task SetStageAsync(string location, string stage, CancellationToken token)
    {
        var blob = Client(location);
        var properties = (await blob.GetPropertiesAsync(cancellationToken: token)).Value;
        var metadata = new Dictionary<string, string>(properties.Metadata, StringComparer.OrdinalIgnoreCase)
        {
            ["stage"] = stage
        };
        await blob.SetMetadataAsync(metadata, new BlobRequestConditions { IfMatch = properties.ETag }, token);
    }

    private static BlobClient Client(string location)
    {
        var parts = location[Prefix.Length..].Split('/', 3);
        var service = Clients.GetOrAdd(parts[0], static account =>
            new BlobServiceClient(new Uri($"https://{account}.blob.core.windows.net"), new WorkloadIdentityCredential()));
        return service.GetBlobContainerClient(parts[1]).GetBlobClient(parts[2]);
    }
}
