using System.Security.Cryptography;

namespace EngineeringProducts.Api.Products.Storage;

/// <summary>
/// Local private artifact storage for development deployments. Files are never served by the API;
/// production deployments should replace this adapter with private, write-once object storage.
/// </summary>
public sealed class FileSystemProductArtifactStore(string rootPath) : IProductArtifactStore
{
    private readonly string _rootPath = Path.GetFullPath(rootPath);

    public async Task<QuarantinedProductArtifact> StoreQuarantinedAsync(
        Guid releaseId,
        Stream content,
        long maximumBytes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!content.CanRead || maximumBytes <= 0)
            throw new ArgumentException("Readable content and a positive upload limit are required.");

        var quarantineDirectory = Path.Combine(_rootPath, "quarantine");
        CreatePrivateDirectory(quarantineDirectory);
        var destination = QuarantinePath(releaseId);
        var temporary = Path.Combine(quarantineDirectory, $"{Guid.NewGuid():N}.upload");
        long bytesWritten = 0;

        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var output = new FileStream(
                temporary,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var buffer = new byte[81920];
                while (true)
                {
                    var read = await content.ReadAsync(buffer, cancellationToken);
                    if (read == 0)
                        break;

                    bytesWritten += read;
                    if (bytesWritten > maximumBytes)
                        throw new ArtifactSizeLimitExceededException(maximumBytes);

                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }

                await output.FlushAsync(cancellationToken);
            }

            if (bytesWritten == 0)
                throw new InvalidDataException("Product package must not be empty.");

            File.Move(temporary, destination, overwrite: false);
            SetPrivateFile(destination);
            return new QuarantinedProductArtifact(
                $"quarantine/{releaseId:N}.zip",
                Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(),
                bytesWritten);
        }
        catch
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
            throw;
        }
    }

    public Task<Stream> OpenPrivateArtifactForValidationAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = File.Exists(QuarantinePath(releaseId))
            ? QuarantinePath(releaseId)
            : PublishedPath(releaseId);
        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task<string> PromoteToPrivatePublishedAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var publishedDirectory = Path.Combine(_rootPath, "published");
        CreatePrivateDirectory(publishedDirectory);
        var source = QuarantinePath(releaseId);
        var destination = PublishedPath(releaseId);

        if (File.Exists(destination) && !File.Exists(source))
            return Task.FromResult($"published/{releaseId:N}.zip");

        File.Move(source, destination, overwrite: false);
        SetPrivateFile(destination);
        return Task.FromResult($"published/{releaseId:N}.zip");
    }

    private void CreatePrivateDirectory(string path)
    {
        Directory.CreateDirectory(path);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static void SetPrivateFile(string path)
    {
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead);
    }

    private string QuarantinePath(Guid releaseId) =>
        Path.Combine(_rootPath, "quarantine", $"{releaseId:N}.zip");

    private string PublishedPath(Guid releaseId) =>
        Path.Combine(_rootPath, "published", $"{releaseId:N}.zip");
}
