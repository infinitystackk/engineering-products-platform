using System.Security.Cryptography;

namespace EngineeringProducts.Api.Products.Storage;

public sealed record QuarantinedProductArtifact(string StorageKey, string Sha256, long ByteLength);

public sealed class ArtifactSizeLimitExceededException(long maximumBytes)
    : Exception($"Product package exceeds the {maximumBytes}-byte upload limit.");

public interface IProductArtifactStore
{
    Task<QuarantinedProductArtifact> StoreQuarantinedAsync(
        Guid releaseId,
        Stream content,
        long maximumBytes,
        CancellationToken cancellationToken);

    Task<Stream> OpenPrivateArtifactForValidationAsync(Guid releaseId, CancellationToken cancellationToken);

    Task<string> PromoteToPrivatePublishedAsync(Guid releaseId, CancellationToken cancellationToken);
}
