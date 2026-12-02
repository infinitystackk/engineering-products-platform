using System.Security.Cryptography;
using System.Collections.Concurrent;
using Amazon.S3;
using Amazon.S3.Model;

namespace EngineeringProducts.Api.Products.Application;

public static class ProductArtifactStorage
{
    private const string S3LocationPrefix = "s3://";
    private static readonly ConcurrentDictionary<string, Lazy<IAmazonS3>> S3Clients = new(StringComparer.Ordinal);

    public static string? Resolve(IConfiguration configuration, IWebHostEnvironment environment, string? relativePath) =>
        Resolve(configuration, environment, relativePath, requireExistingFile: true);

    private static string? Resolve(IConfiguration configuration, IWebHostEnvironment environment, string? relativePath,
        bool requireExistingFile)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath) || relativePath.Contains('\\')) return null;
        var relativeParts = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var isDeliveryPackage = relativeParts.Length >= 2 && relativeParts[0] == "delivery-products";
        var isOwnerArtifact = relativeParts.Length == 4 && relativeParts[0] == "owner-artifacts";
        var isValidatedArtifact = relativeParts.Length == 2 && relativeParts[0] == "validated-artifacts";
        if ((!isDeliveryPackage && !isOwnerArtifact && relativeParts.Length < 2) ||
            relativeParts.Any(part => part is "." or "..")) return null;

        if (AzureBlobArtifactStorage.IsConfigured(configuration))
            return AzureBlobArtifactStorage.Resolve(configuration, relativeParts);

        if (string.Equals(configuration["ProductRegistry:StorageProvider"], "S3", StringComparison.OrdinalIgnoreCase))
        {
            var bucket = configuration["ProductRegistry:S3Bucket"];
            if (string.IsNullOrWhiteSpace(bucket)) return null;
            if (!isOwnerArtifact && !isDeliveryPackage && !isValidatedArtifact) return null;
            var storagePrefix = isOwnerArtifact ? "candidate" : isDeliveryPackage ? "published" : "validated";
            var key = string.Join('/', new[] { storagePrefix }.Concat(relativeParts[1..]));
            return $"{S3LocationPrefix}{bucket}/{key}";
        }

        var configuredRoot = isOwnerArtifact
            ? configuration["ProductRegistry:UploadArtifactsPath"]
            : isDeliveryPackage
                ? configuration["ProductRegistry:DeliveryArtifactsPath"]
                : isValidatedArtifact
                    ? configuration["ProductRegistry:ValidatedArtifactsPath"]
                    : configuration["ProductRegistry:ArtifactsPath"];
        var artifactRoot = Path.Combine(environment.ContentRootPath, "..", "..", "..", "artifacts");
        var fallbackRoot = isOwnerArtifact
            ? Path.Combine(artifactRoot, "uploads")
            : isDeliveryPackage ? Path.Combine(artifactRoot, "delivery-products")
            : isValidatedArtifact ? Path.Combine(artifactRoot, "validated")
            : Path.Combine(artifactRoot, "demo");
        var root = Path.GetFullPath(configuredRoot ?? fallbackRoot);
        if (isDeliveryPackage || isOwnerArtifact || isValidatedArtifact) relativeParts = relativeParts[1..];
        var fullPath = Path.GetFullPath(Path.Combine(relativeParts), root);
        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return null;

        var rootDirectory = new DirectoryInfo(root);
        if (!rootDirectory.Exists || rootDirectory.LinkTarget is not null ||
            (rootDirectory.Attributes & FileAttributes.ReparsePoint) != 0) return null;
        var directory = root;
        foreach (var part in relativeParts[..^1])
        {
            directory = Path.Combine(directory, part);
            var directoryInfo = new DirectoryInfo(directory);
            if (!directoryInfo.Exists || directoryInfo.LinkTarget is not null ||
                (directoryInfo.Attributes & FileAttributes.ReparsePoint) != 0) return null;
        }
        var file = new FileInfo(fullPath);
        if (file.LinkTarget is not null) return null;
        if (file.Exists) return (file.Attributes & FileAttributes.ReparsePoint) == 0 ? fullPath : null;
        return !requireExistingFile && !Directory.Exists(fullPath) ? fullPath : null;
    }

    public static async Task<string> StoreOwnerUploadAsync(IConfiguration configuration, IWebHostEnvironment environment,
        Guid tenantId, Guid productId, Stream package, CancellationToken cancellationToken)
    {
        if (AzureBlobArtifactStorage.IsConfigured(configuration))
        {
            var relativePath = $"owner-artifacts/{tenantId:D}/{productId:D}/{Guid.NewGuid():N}.zip";
            var location = Resolve(configuration, environment, relativePath)
                ?? throw new IOException("Private Azure artifact storage is not configured.");
            await AzureBlobArtifactStorage.UploadAsync(location, package, "candidate", cancellationToken);
            return relativePath;
        }

        if (string.Equals(configuration["ProductRegistry:StorageProvider"], "S3", StringComparison.OrdinalIgnoreCase))
        {
            var bucket = configuration["ProductRegistry:S3Bucket"];
            if (string.IsNullOrWhiteSpace(bucket)) throw new IOException("Private artifact bucket is not configured.");
            var relativePath = $"owner-artifacts/{tenantId:D}/{productId:D}/{Guid.NewGuid():N}.zip";
            var key = $"candidate/{tenantId:D}/{productId:D}/{relativePath[(relativePath.LastIndexOf('/') + 1)..]}";
            await using var buffered = new MemoryStream();
            await package.CopyToAsync(buffered, cancellationToken);
            var sha256 = Convert.ToHexString(SHA256.HashData(buffered.ToArray())).ToLowerInvariant();
            buffered.Position = 0;
            var client = CreateS3Client(configuration);
            var request = new PutObjectRequest
            {
                BucketName = bucket,
                Key = key,
                InputStream = buffered,
                AutoCloseStream = false,
                ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256,
                ContentType = "application/zip",
                TagSet = [new Tag { Key = "stage", Value = "candidate" }]
            };
            request.Metadata["sha256"] = sha256;
            await client.PutObjectAsync(request, cancellationToken);
            return relativePath;
        }

        var root = Path.GetFullPath(configuration["ProductRegistry:UploadArtifactsPath"] ??
            Path.Combine(environment.ContentRootPath, "..", "..", "..", "artifacts", "uploads"));
        Directory.CreateDirectory(root);
        EnsureOrdinaryDirectory(root);
        var tenantDirectory = Path.Combine(root, tenantId.ToString("D"));
        Directory.CreateDirectory(tenantDirectory);
        EnsureOrdinaryDirectory(tenantDirectory);
        var productDirectory = Path.Combine(tenantDirectory, productId.ToString("D"));
        Directory.CreateDirectory(productDirectory);
        EnsureOrdinaryDirectory(productDirectory);
        var fileName = $"{Guid.NewGuid():N}.zip";
        var path = Path.Combine(productDirectory, fileName);
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous | FileOptions.WriteThrough);
            await package.CopyToAsync(output, cancellationToken);
            await output.FlushAsync(cancellationToken);
            return $"owner-artifacts/{tenantId:D}/{productId:D}/{fileName}";
        }
        catch
        {
            if (File.Exists(path)) File.Delete(path);
            throw;
        }
    }

    public static async Task PromoteAsync(IConfiguration configuration, IWebHostEnvironment environment,
        string sourceRelativePath, string destinationRelativePath, string stage, CancellationToken cancellationToken)
    {
        if (string.Equals(sourceRelativePath, destinationRelativePath, StringComparison.Ordinal)) return;
        var source = Resolve(configuration, environment, sourceRelativePath)
            ?? throw new IOException("Source artifact is unavailable.");
        var destination = Resolve(configuration, environment, destinationRelativePath);
        if (AzureBlobArtifactStorage.IsConfigured(configuration))
        {
            if (destination is null) throw new IOException("Destination artifact path is invalid.");
            await using var stream = await AzureBlobArtifactStorage.OpenReadAsync(source, cancellationToken)
                ?? throw new IOException("Source artifact is unavailable.");
            await AzureBlobArtifactStorage.UploadAsync(destination, stream, stage, cancellationToken);
            return;
        }
        if (destination is null && !string.Equals(configuration["ProductRegistry:StorageProvider"], "S3", StringComparison.OrdinalIgnoreCase))
        {
            CreateLocalDestinationDirectories(configuration, environment, destinationRelativePath);
            destination = Resolve(configuration, environment, destinationRelativePath, requireExistingFile: false);
        }
        if (destination is null) throw new IOException("Destination artifact path is invalid.");

        if (source.StartsWith(S3LocationPrefix, StringComparison.Ordinal) &&
            destination.StartsWith(S3LocationPrefix, StringComparison.Ordinal))
        {
            if (!TryGetS3Object(source, out var sourceBucket, out var sourceKey) ||
                !TryGetS3Object(destination, out var destinationBucket, out var destinationKey))
                throw new IOException("S3 artifact location is invalid.");
            var client = CreateS3Client(configuration);
            await client.CopyObjectAsync(new CopyObjectRequest
            {
                SourceBucket = sourceBucket,
                SourceKey = sourceKey,
                DestinationBucket = destinationBucket,
                DestinationKey = destinationKey,
                ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256,
                MetadataDirective = S3MetadataDirective.COPY,
                TaggingDirective = TaggingDirective.REPLACE,
                TagSet = [new Tag { Key = "stage", Value = stage }]
            }, cancellationToken);
            return;
        }

        if (source.StartsWith(S3LocationPrefix, StringComparison.Ordinal) ||
            destination.StartsWith(S3LocationPrefix, StringComparison.Ordinal))
            throw new IOException("Artifact source and destination storage providers do not match.");
        var destinationDirectory = Path.GetDirectoryName(destination)
            ?? throw new IOException("Artifact destination directory is invalid.");
        Directory.CreateDirectory(destinationDirectory);
        EnsureOrdinaryDirectory(destinationDirectory);
        File.Copy(source, destination, overwrite: false);
    }

    public static async Task SetStageAsync(IConfiguration configuration, IWebHostEnvironment environment,
        string? relativePath, string stage, CancellationToken cancellationToken)
    {
        var location = Resolve(configuration, environment, relativePath);
        if (location is not null && AzureBlobArtifactStorage.IsLocation(location))
        {
            await AzureBlobArtifactStorage.SetStageAsync(location, stage, cancellationToken);
            return;
        }
        if (location is null || !location.StartsWith(S3LocationPrefix, StringComparison.Ordinal)) return;
        if (!TryGetS3Object(location, out var bucket, out var key)) throw new IOException("S3 artifact location is invalid.");
        await CreateS3Client(configuration).PutObjectTaggingAsync(new PutObjectTaggingRequest
        {
            BucketName = bucket,
            Key = key,
            Tagging = new Tagging { TagSet = [new Tag { Key = "stage", Value = stage }] }
        }, cancellationToken);
    }

    public static void DeleteOwnerUpload(IConfiguration configuration, IWebHostEnvironment environment, string? relativePath)
    {
        // Candidate objects are append-only for the API role. Lifecycle expiration removes
        // orphaned drafts; publication and review identities never receive delete access.
        if (AzureBlobArtifactStorage.IsConfigured(configuration)) return;
        if (string.Equals(configuration["ProductRegistry:StorageProvider"], "S3", StringComparison.OrdinalIgnoreCase)) return;
        var resolved = Resolve(configuration, environment, relativePath);
        if (resolved is not null) File.Delete(resolved);
    }

    public static async Task<Stream?> OpenReadAsync(IConfiguration configuration, IWebHostEnvironment environment,
        string? relativePath, CancellationToken cancellationToken)
    {
        var location = Resolve(configuration, environment, relativePath);
        if (location is null) return null;
        if (AzureBlobArtifactStorage.IsLocation(location))
            return await AzureBlobArtifactStorage.OpenReadAsync(location, cancellationToken);
        if (!location.StartsWith(S3LocationPrefix, StringComparison.Ordinal))
            return File.Exists(location) ? File.OpenRead(location) : null;

        var remainder = location[S3LocationPrefix.Length..];
        var separator = remainder.IndexOf('/');
        if (separator <= 0 || separator == remainder.Length - 1) return null;
        var client = CreateS3Client(configuration);
        try
        {
            var response = await client.GetObjectAsync(remainder[..separator], remainder[(separator + 1)..], cancellationToken);
            return new OwnedS3ObjectStream(response);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
        catch
        {
            throw;
        }
    }

    public static async Task<bool> ExistsAsync(IConfiguration configuration, IWebHostEnvironment environment,
        string? relativePath, CancellationToken cancellationToken)
    {
        var location = Resolve(configuration, environment, relativePath);
        if (location is null) return false;
        if (AzureBlobArtifactStorage.IsLocation(location))
            return await AzureBlobArtifactStorage.MetadataAsync(location, cancellationToken) is not null;
        if (!location.StartsWith(S3LocationPrefix, StringComparison.Ordinal)) return File.Exists(location);
        if (!TryGetS3Object(location, out var bucket, out var key)) return false;
        try
        {
            await CreateS3Client(configuration).GetObjectMetadataAsync(bucket, key, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public static async Task<IReadOnlyDictionary<string, string>?> GetMetadataAsync(IConfiguration configuration,
        IWebHostEnvironment environment, string? relativePath, CancellationToken cancellationToken)
    {
        var location = Resolve(configuration, environment, relativePath);
        if (location is null) return null;
        if (AzureBlobArtifactStorage.IsLocation(location))
            return await AzureBlobArtifactStorage.MetadataAsync(location, cancellationToken);
        if (!location.StartsWith(S3LocationPrefix, StringComparison.Ordinal))
        {
            var file = new FileInfo(location);
            return file.Exists
                ? new Dictionary<string, string>
                {
                    ["content-length"] = file.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["last-modified-utc"] = file.LastWriteTimeUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
                }
                : null;
        }
        if (!TryGetS3Object(location, out var bucket, out var key)) return null;
        try
        {
            var response = await CreateS3Client(configuration).GetObjectMetadataAsync(bucket, key, cancellationToken);
            var metadata = response.Metadata.Keys.ToDictionary(name => name, name => response.Metadata[name], StringComparer.OrdinalIgnoreCase);
            metadata["content-length"] = response.ContentLength.ToString(System.Globalization.CultureInfo.InvariantCulture);
            metadata["content-type"] = response.Headers.ContentType ?? string.Empty;
            return metadata;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public static string? CreateAuthorizedDownloadUrl(IConfiguration configuration, IWebHostEnvironment environment,
        string? relativePath, TimeSpan lifetime)
    {
        var location = Resolve(configuration, environment, relativePath);
        if (location is null || !location.StartsWith(S3LocationPrefix, StringComparison.Ordinal)) return null;
        var remainder = location[S3LocationPrefix.Length..];
        var separator = remainder.IndexOf('/');
        if (separator <= 0 || separator == remainder.Length - 1) return null;
        var client = CreateS3Client(configuration);
        return client.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = remainder[..separator],
            Key = remainder[(separator + 1)..],
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(lifetime)
        });
    }

    private static void EnsureOrdinaryDirectory(string path)
    {
        var directory = new DirectoryInfo(path);
        if (!directory.Exists || directory.LinkTarget is not null || (directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Artifact storage path must be a regular directory without symbolic links.");
    }

    public static async Task<bool> VerifySha256Async(string path, string expectedSha256, CancellationToken cancellationToken)
    {
        try
        {
            if (AzureBlobArtifactStorage.IsLocation(path))
            {
                await using var blob = await AzureBlobArtifactStorage.OpenReadAsync(path, cancellationToken);
                if (blob is null) return false;
                var digest = await SHA256.HashDataAsync(blob, cancellationToken);
                return CryptographicOperations.FixedTimeEquals(digest, Convert.FromHexString(expectedSha256));
            }

            if (path.StartsWith(S3LocationPrefix, StringComparison.Ordinal))
            {
                var remainder = path[S3LocationPrefix.Length..];
                var separator = remainder.IndexOf('/');
                if (separator <= 0 || separator == remainder.Length - 1) return false;
                var client = CreateS3Client(new ConfigurationBuilder().Build());
                using var response = await client.GetObjectAsync(remainder[..separator], remainder[(separator + 1)..], cancellationToken);
                await using var objectStream = response.ResponseStream;
                var objectHash = await SHA256.HashDataAsync(objectStream, cancellationToken);
                return CryptographicOperations.FixedTimeEquals(objectHash, Convert.FromHexString(expectedSha256));
            }

            await using var stream = File.OpenRead(path);
            var actual = await SHA256.HashDataAsync(stream, cancellationToken);
            var expected = Convert.FromHexString(expectedSha256);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or Azure.RequestFailedException)
        {
            return false;
        }
    }

    private static IAmazonS3 CreateS3Client(IConfiguration configuration)
    {
        var serviceUrl = configuration["ProductRegistry:S3ServiceUrl"];
        var key = serviceUrl ?? "aws-default-region-from-environment";
        return S3Clients.GetOrAdd(key, _ => new Lazy<IAmazonS3>(() => string.IsNullOrWhiteSpace(serviceUrl)
            ? new AmazonS3Client()
            : new AmazonS3Client(new AmazonS3Config { ServiceURL = serviceUrl, ForcePathStyle = true }))).Value;
    }

    private static bool TryGetS3Object(string location, out string bucket, out string key)
    {
        var remainder = location.StartsWith(S3LocationPrefix, StringComparison.Ordinal)
            ? location[S3LocationPrefix.Length..]
            : string.Empty;
        var separator = remainder.IndexOf('/');
        bucket = separator > 0 ? remainder[..separator] : string.Empty;
        key = separator > 0 && separator < remainder.Length - 1 ? remainder[(separator + 1)..] : string.Empty;
        return bucket.Length > 0 && key.Length > 0;
    }

    private static void CreateLocalDestinationDirectories(IConfiguration configuration,
        IWebHostEnvironment environment, string relativePath)
    {
        var parts = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || parts.Any(part => part is "." or ".."))
            throw new IOException("Artifact destination path is invalid.");
        var configuredRoot = parts[0] switch
        {
            "delivery-products" => configuration["ProductRegistry:DeliveryArtifactsPath"],
            "validated-artifacts" => configuration["ProductRegistry:ValidatedArtifactsPath"],
            _ => throw new IOException("Artifact destination must use a managed artifact prefix.")
        };
        var artifactRoot = Path.Combine(environment.ContentRootPath, "..", "..", "..", "artifacts");
        var fallbackRoot = parts[0] == "delivery-products"
            ? Path.Combine(artifactRoot, "delivery-products")
            : Path.Combine(artifactRoot, "validated");
        var root = Path.GetFullPath(configuredRoot ?? fallbackRoot);
        Directory.CreateDirectory(root);
        EnsureOrdinaryDirectory(root);
        var directory = root;
        foreach (var part in parts[1..^1])
        {
            directory = Path.Combine(directory, part);
            Directory.CreateDirectory(directory);
            EnsureOrdinaryDirectory(directory);
        }
    }

    private sealed class OwnedS3ObjectStream(GetObjectResponse response) : Stream
    {
        private readonly Stream _inner = response.ResponseStream;
        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => _inner.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing) response.Dispose();
            base.Dispose(disposing);
        }
        public override async ValueTask DisposeAsync()
        {
            await response.ResponseStream.DisposeAsync();
            response.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
