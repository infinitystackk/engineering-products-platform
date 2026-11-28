using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Factory;

namespace EngineeringProducts.ProductFactory.Worker;

/// <summary>
/// Builds a deterministic ZIP from a trusted, declarative source directory.
/// This class is hosted by a separate worker process, not by the public API.
/// </summary>
public sealed class DeterministicProductPackageBuilder(ProductPackageInspector inspector)
{
    private static readonly DateTimeOffset StableTimestamp =
        new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public async Task<ProductPackageBuildResult> BuildAsync(
        string sourceDirectory,
        string outputDirectory,
        ProductBuildRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);

        var sourceRoot = Path.GetFullPath(sourceDirectory);
        var outputRoot = Path.GetFullPath(outputDirectory);
        if (!Directory.Exists(sourceRoot))
            throw new DirectoryNotFoundException($"Product source directory does not exist: {sourceRoot}");

        var rootAttributes = File.GetAttributes(sourceRoot);
        if ((rootAttributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Product source root must not be a symbolic link or reparse point.");

        var outputRelativeToSource = Path.GetRelativePath(sourceRoot, outputRoot);
        if (outputRelativeToSource == "." ||
            (!outputRelativeToSource.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
             outputRelativeToSource != ".." && !Path.IsPathRooted(outputRelativeToSource)))
            throw new InvalidOperationException("Output directory must be outside the product source tree.");

        var files = EnumerateFilesSafely(sourceRoot);
        if (files.Count == 0)
            throw new InvalidOperationException("Product source directory must contain at least one regular file.");

        Directory.CreateDirectory(outputRoot);
        var artifactFileName = $"{request.ProductSlug}-{request.Version}.zip";
        var manifestFileName = "product-manifest.json";
        var artifactPath = Path.Combine(outputRoot, artifactFileName);
        var manifestPath = Path.Combine(outputRoot, manifestFileName);
        var temporaryArtifactPath = Path.Combine(outputRoot, $".{artifactFileName}.{Guid.NewGuid():N}.tmp");
        var temporaryManifestPath = Path.Combine(outputRoot, $".{manifestFileName}.{Guid.NewGuid():N}.tmp");

        var artifactMoved = false;
        var manifestMoved = false;
        try
        {
            await using (var output = new FileStream(
                temporaryArtifactPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                bufferSize: 81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
                {
                    foreach (var file in files)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var entry = archive.CreateEntry(file.ArchivePath, CompressionLevel.Optimal);
                        entry.LastWriteTime = StableTimestamp;
                        entry.ExternalAttributes = unchecked((int)0x81A40000);

                        await using var input = new FileStream(
                            file.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                            bufferSize: 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                        await using var destination = entry.Open();
                        await input.CopyToAsync(destination, cancellationToken);
                    }
                }

                await output.FlushAsync(cancellationToken);
            }

            long packageBytes;
            string digest;
            await using (var package = new FileStream(
                temporaryArtifactPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                packageBytes = package.Length;
                if (packageBytes > int.MaxValue)
                    throw new InvalidOperationException("Generated package exceeds the supported in-memory inspection size.");

                using var hash = SHA256.Create();
                digest = Convert.ToHexString(await hash.ComputeHashAsync(package, cancellationToken)).ToLowerInvariant();
            }

            var manifest = new ProductManifest(
                "1.0",
                request.ProductSlug,
                request.Version,
                request.Title,
                request.Description,
                request.Category,
                "zip",
                artifactFileName,
                digest);

            await using (var package = new FileStream(
                temporaryArtifactPath, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var inspection = await inspector.InspectAsync(manifest, package, cancellationToken);
                if (!inspection.IsValid)
                    throw new InvalidOperationException(
                        $"Generated package failed inspection: {string.Join("; ", inspection.Errors)}");
            }

            var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, ManifestJsonOptions);
            await File.WriteAllBytesAsync(temporaryManifestPath, manifestBytes, cancellationToken);

            var artifactExists = File.Exists(artifactPath);
            var manifestExists = File.Exists(manifestPath);
            if (artifactExists || manifestExists)
            {
                if (artifactExists && manifestExists)
                {
                    var existingArtifact = await File.ReadAllBytesAsync(artifactPath, cancellationToken);
                    var existingManifest = await File.ReadAllBytesAsync(manifestPath, cancellationToken);
                    var generatedArtifact = await File.ReadAllBytesAsync(temporaryArtifactPath, cancellationToken);
                    if (existingArtifact.AsSpan().SequenceEqual(generatedArtifact) &&
                        existingManifest.AsSpan().SequenceEqual(manifestBytes))
                        return new ProductPackageBuildResult(artifactPath, manifestPath, manifest, digest, packageBytes, files.Count);
                }

                throw new InvalidOperationException("A different or incomplete artifact already exists for this product version; releases are immutable.");
            }

            File.Move(temporaryArtifactPath, artifactPath);
            artifactMoved = true;
            File.Move(temporaryManifestPath, manifestPath);
            manifestMoved = true;

            return new ProductPackageBuildResult(
                artifactPath, manifestPath, manifest, digest, packageBytes, files.Count);
        }
        finally
        {
            if (artifactMoved && !manifestMoved && File.Exists(artifactPath))
                File.Delete(artifactPath);
            if (File.Exists(temporaryArtifactPath))
                File.Delete(temporaryArtifactPath);
            if (File.Exists(temporaryManifestPath))
                File.Delete(temporaryManifestPath);
        }
    }

    private static void ValidateRequest(ProductBuildRequest request)
    {
        if (request.PriceMinorUnits is < 0 or > 1_000_000 || request.Currency is null || request.Currency.Length != 3 || request.Currency.Any(character => character is < 'A' or > 'Z'))
            throw new ArgumentException("Price must be between 0 and 1000000 minor units and currency must be a three-letter uppercase code.", nameof(request));
        if (request.PackageFormat != "zip")
            throw new ArgumentException("The deterministic worker currently supports ZIP packages only.", nameof(request));

        var manifest = new ProductManifest(
            "1.0", request.ProductSlug, request.Version, request.Title, request.Description,
            request.Category, "zip", $"{request.ProductSlug}-{request.Version}.zip", new string('0', 64));
        var errors = ProductManifestValidator.Validate(manifest)
            .Where(error => !error.StartsWith("Sha256", StringComparison.Ordinal))
            .ToArray();
        if (errors.Length > 0)
            throw new ArgumentException($"Invalid product build request: {string.Join("; ", errors)}", nameof(request));
    }

    private static List<SourceFile> EnumerateFilesSafely(string root)
    {
        var files = new List<SourceFile>();
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            foreach (var path in Directory.EnumerateFileSystemEntries(directory)
                         .OrderBy(value => value, StringComparer.Ordinal))
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException($"Symbolic links and reparse points are not allowed: {path}");

                if ((attributes & FileAttributes.Directory) != 0)
                {
                    pending.Push(path);
                    continue;
                }

                if ((attributes & FileAttributes.Device) != 0)
                    throw new InvalidOperationException($"Special filesystem entries are not allowed: {path}");

                var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
                if (!IsSafeArchivePath(relative))
                    throw new InvalidOperationException($"Unsafe source file path: {relative}");

                files.Add(new SourceFile(path, relative));
            }
        }

        var duplicate = files.GroupBy(file => file.ArchivePath, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException($"Source contains paths that collide across common filesystems: {duplicate.Key}");

        return files.OrderBy(file => file.ArchivePath, StringComparer.Ordinal).ToList();
    }

    private static bool IsSafeArchivePath(string path) =>
        !string.IsNullOrWhiteSpace(path) &&
        !path.StartsWith("/", StringComparison.Ordinal) &&
        !path.Contains('\\') &&
        !path.Contains(':') &&
        path.Split('/').All(segment => segment.Length > 0 && segment is not ("." or ".."));

    private sealed record SourceFile(string FullPath, string ArchivePath);
}
