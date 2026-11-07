using System.Security.Cryptography;

namespace EngineeringProducts.Api.Artifacts.Storage;

public sealed record StoredPlatformArtifact(string StorageKey, string Sha256, long ByteLength);

public interface IPlatformArtifactStore
{
    Task<StoredPlatformArtifact> StoreAsync(Guid artifactId, Stream content, long maximumBytes, CancellationToken cancellationToken);
    Task<Stream> OpenReadAsync(Guid artifactId, CancellationToken cancellationToken);
    Task DeleteAsync(Guid artifactId, CancellationToken cancellationToken);
}