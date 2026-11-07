using System.Security.Cryptography;

namespace EngineeringProducts.Api.Artifacts.Storage;

/// <summary>Private local artifact storage for development. Production should use private write-once object storage.</summary>
public sealed class FileSystemPlatformArtifactStore(string rootPath) : IPlatformArtifactStore
{
    private readonly string _root = Path.GetFullPath(rootPath);

    public async Task<StoredPlatformArtifact> StoreAsync(Guid artifactId, Stream content, long maximumBytes, CancellationToken cancellationToken)
    {
        if (!content.CanRead || maximumBytes <= 0) throw new ArgumentException("Readable content and a positive size limit are required.");
        Directory.CreateDirectory(_root);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(_root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var temporary = Path.Combine(_root, $"{Guid.NewGuid():N}.upload");
        var destination = PathFor(artifactId);
        long length = 0;
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var buffer = new byte[81920];
                while (true)
                {
                    var read = await content.ReadAsync(buffer, cancellationToken);
                    if (read == 0) break;
                    length += read;
                    if (length > maximumBytes) throw new InvalidDataException("Artifact exceeds the configured upload limit.");
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                await output.FlushAsync(cancellationToken);
            }
            if (length == 0) throw new InvalidDataException("Artifact must not be empty.");
            File.Move(temporary, destination, overwrite: false);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(destination, UnixFileMode.UserRead);
            return new($"artifacts/{artifactId:N}.bin", Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(), length);
        }
        catch
        {
            if (File.Exists(temporary)) File.Delete(temporary);
            throw;
        }
    }

    public Task<Stream> OpenReadAsync(Guid artifactId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stream stream = new FileStream(PathFor(artifactId), FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(Guid artifactId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = PathFor(artifactId);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private string PathFor(Guid artifactId) => Path.Combine(_root, $"{artifactId:N}.bin");
}