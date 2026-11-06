using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using EngineeringProducts.Api.Products.Contracts;

namespace EngineeringProducts.Api.Products.Factory;

/// <summary>
/// Validates package bytes and archive metadata without extracting files or persisting artifacts.
/// The bounded in-memory staging buffer keeps this first ingestion slice storage-provider-neutral.
/// </summary>
public sealed class ProductPackageInspector(ProductPackageInspectionOptions? options = null)
{
    private readonly ProductPackageInspectionOptions _options = options ?? new ProductPackageInspectionOptions();

    public async Task<ProductPackageInspectionResult> InspectAsync(
        ProductManifest manifest,
        Stream package,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(package);

        var errors = ProductManifestValidator.Validate(manifest).ToList();
        if (!package.CanRead)
            errors.Add("Package stream must be readable.");

        if (_options.MaxPackageBytes <= 0 || _options.MaxPackageBytes > int.MaxValue ||
            _options.MaxArchiveEntries <= 0 || _options.MaxExpandedBytes <= 0 || _options.MaxEntryBytes <= 0)
            throw new InvalidOperationException("Package inspection limits must all be positive.");

        if (errors.Count > 0 || !package.CanRead)
            return Invalid(errors, string.Empty, 0, 0, 0);

        await using var staged = new MemoryStream();
        var buffer = new byte[81920];
        long packageBytes = 0;

        while (true)
        {
            var read = await package.ReadAsync(buffer, cancellationToken);
            if (read == 0)
                break;

            packageBytes += read;
            if (packageBytes > _options.MaxPackageBytes)
            {
                errors.Add($"Package exceeds the {_options.MaxPackageBytes}-byte limit.");
                return Invalid(errors, string.Empty, packageBytes, 0, 0);
            }

            await staged.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        if (packageBytes == 0)
        {
            errors.Add("Package must not be empty.");
            return Invalid(errors, string.Empty, 0, 0, 0);
        }

        var bytes = staged.GetBuffer().AsSpan(0, checked((int)staged.Length));
        var actualSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        if (!string.Equals(actualSha256, manifest.Sha256, StringComparison.OrdinalIgnoreCase))
            errors.Add("Package SHA-256 does not match the manifest.");

        staged.Position = 0;
        var archive = manifest.PackageFormat switch
        {
            "zip" => await InspectZipAsync(staged, errors, cancellationToken),
            "tar.gz" => await InspectTarGzipAsync(staged, errors, cancellationToken),
            _ => new ArchiveInspection(0, 0)
        };

        return new ProductPackageInspectionResult(
            errors.Count == 0,
            errors,
            actualSha256,
            packageBytes,
            archive.EntryCount,
            archive.ExpandedBytes);
    }

    private async Task<ArchiveInspection> InspectZipAsync(
        Stream stream,
        List<string> errors,
        CancellationToken cancellationToken)
    {
        var count = 0;
        long expanded = 0;

        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                count++;

                if (count > _options.MaxArchiveEntries)
                {
                    errors.Add($"Archive exceeds the {_options.MaxArchiveEntries}-entry limit.");
                    break;
                }

                if (!IsSafeArchivePath(entry.FullName))
                    errors.Add($"Archive contains an unsafe path: {entry.FullName}");

                var unixFileType = (entry.ExternalAttributes >> 16) & 0xF000;
                if (unixFileType != 0 && unixFileType != 0x8000 && unixFileType != 0x4000)
                    errors.Add($"Archive contains a link or special file: {entry.FullName}");

                if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                    continue;

                if (entry.Length > _options.MaxEntryBytes)
                {
                    errors.Add($"Archive entry exceeds the per-entry size limit: {entry.FullName}");
                    continue;
                }

                await using var content = entry.Open();
                var actualEntryBytes = await CountBytesAsync(content, _options.MaxEntryBytes, cancellationToken);
                expanded = checked(expanded + actualEntryBytes);
                if (actualEntryBytes != entry.Length)
                    errors.Add($"Archive entry size does not match its directory metadata: {entry.FullName}");
                if (expanded > _options.MaxExpandedBytes)
                {
                    errors.Add($"Archive exceeds the {_options.MaxExpandedBytes}-byte expanded-size limit.");
                    break;
                }
            }
        }
        catch (InvalidDataException)
        {
            errors.Add("ZIP archive is malformed or contains invalid compressed data.");
        }
        catch (IOException)
        {
            errors.Add("ZIP archive could not be read.");
        }

        if (count == 0)
            errors.Add("Archive must contain at least one entry.");

        return new ArchiveInspection(count, expanded);
    }

    private async Task<ArchiveInspection> InspectTarGzipAsync(
        Stream stream,
        List<string> errors,
        CancellationToken cancellationToken)
    {
        var count = 0;
        long expanded = 0;

        try
        {
            await using var gzip = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
            using var reader = new TarReader(gzip, leaveOpen: true);

            TarEntry? entry;
            while ((entry = reader.GetNextEntry(copyData: false)) is not null)
            {
                cancellationToken.ThrowIfCancellationRequested();
                count++;

                if (count > _options.MaxArchiveEntries)
                {
                    errors.Add($"Archive exceeds the {_options.MaxArchiveEntries}-entry limit.");
                    break;
                }

                if (!IsSafeArchivePath(entry.Name))
                    errors.Add($"Archive contains an unsafe path: {entry.Name}");

                if (entry.EntryType == TarEntryType.Directory)
                    continue;

                if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile or TarEntryType.ContiguousFile))
                {
                    errors.Add($"Archive contains an unsupported link or special entry: {entry.Name}");
                    continue;
                }

                if (entry.Length > _options.MaxEntryBytes)
                {
                    errors.Add($"Archive entry exceeds the per-entry size limit: {entry.Name}");
                    continue;
                }

                if (entry.DataStream is not null)
                {
                    var actualEntryBytes = await CountBytesAsync(entry.DataStream, _options.MaxEntryBytes, cancellationToken);
                    expanded = checked(expanded + actualEntryBytes);
                    if (actualEntryBytes != entry.Length)
                        errors.Add($"Archive entry size does not match its header: {entry.Name}");
                }

                if (expanded > _options.MaxExpandedBytes)
                {
                    errors.Add($"Archive exceeds the {_options.MaxExpandedBytes}-byte expanded-size limit.");
                    break;
                }
            }
        }
        catch (InvalidDataException)
        {
            errors.Add("TAR.GZ archive is malformed or contains invalid compressed data.");
        }
        catch (IOException)
        {
            errors.Add("TAR.GZ archive could not be read.");
        }

        if (count == 0)
            errors.Add("Archive must contain at least one entry.");

        return new ArchiveInspection(count, expanded);
    }

    private static bool IsSafeArchivePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\0') || path.StartsWith("/", StringComparison.Ordinal))
            return false;

        var normalized = path.Replace('\\', '/');
        if (normalized.StartsWith("//", StringComparison.Ordinal) ||
            (normalized.Length >= 2 && char.IsAsciiLetter(normalized[0]) && normalized[1] == ':'))
            return false;

        var segments = normalized.Split('/');
        if (segments.Length > 1 && segments[^1].Length == 0)
            segments = segments[..^1];
        return segments.All(segment => segment.Length > 0 && segment is not ("." or ".."));
    }

    private static async Task<long> CountBytesAsync(
        Stream stream,
        long limit,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long total = 0;

        while (true)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken);
            if (read == 0)
                return total;

            total += read;
            if (total > limit)
                throw new InvalidDataException("Archive entry exceeds configured size limit.");
        }
    }

    private static ProductPackageInspectionResult Invalid(
        IReadOnlyList<string> errors,
        string sha256,
        long packageBytes,
        int entryCount,
        long expandedBytes) =>
        new(false, errors, sha256, packageBytes, entryCount, expandedBytes);

    private sealed record ArchiveInspection(int EntryCount, long ExpandedBytes);
}
