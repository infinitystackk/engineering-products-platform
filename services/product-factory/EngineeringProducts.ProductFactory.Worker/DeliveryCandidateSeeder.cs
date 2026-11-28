using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Products.Factory;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.ProductFactory.Worker;

/// <summary>
/// Registers the already-built delivery ZIPs as private review candidates. It does not publish them.
/// </summary>
internal static class DeliveryCandidateSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static readonly Candidate[] Candidates =
    [
        new("ai-data/engineering-ai-data", "ai-data",
            "SRE and service teams analyzing authorized metric exports offline",
            ["Detects robust metric outliers", "Groups temporally adjacent anomalies", "Emits explainable low-confidence investigation leads"],
            "Python 3.9+ and bounded CSV metric exports; this is an offline AIOps CLI candidate, not a hosted platform or cloud integration."),
        new("product-factory/issue-triage-cli", "productivity",
            "Engineering leads maintaining exported issue backlogs",
            ["Summarizes open and closed issues", "Identifies stale open work", "Reports common labels"],
            "UTF-8 CSV export with the fields documented in the package usage guide."),
        new("security/credential-tripwire", "security",
            "Developers and repository maintainers checking source trees locally or in CI",
            ["Scans files offline and read-only", "Redacts matched values", "Reports incomplete scans"],
            "A readable source directory; scans are heuristic and are not a substitute for a dedicated secret scanner."),
        new("devops/image-baseline-guard", "devops",
            "Teams applying lightweight Dockerfile review before image builds",
            ["Flags mutable base image references", "Checks runtime user declarations", "Detects remote ADD and pipe-to-shell patterns"],
            "A Dockerfile; this static checker does not build or inspect container images."),
        new("observability/service-readiness-probe", "observability",
            "Developers and CI jobs checking one HTTP(S) readiness endpoint",
            ["Bounds timeout and retry count", "Reports status and latency", "Omits URL query strings from output"],
            "Python 3.9+ and an endpoint the operator is authorized to probe."),
        new("devops/env-contract-auditor", "devops",
            "Teams comparing documented environment keys with deployment configuration",
            ["Finds missing and unexpected keys", "Flags duplicate, blank and placeholder entries", "Never prints configuration values"],
            "A key contract and dotenv-style input; it does not evaluate shell syntax or validate secret values."),
        new("devops/ado-variable-search", "devops",
            "Azure DevOps administrators, platform engineers, security engineers, and pipeline maintainers",
            ["Discovers accessible projects and build definitions", "Matches variable names in pipeline definitions and variable groups", "Optionally inspects configured pipeline YAML without exporting values", "Reports scan completeness and permission failures"],
            "PowerShell 7.2+ and Azure DevOps Services read access; Code Read is additionally required for optional repository YAML inspection. The candidate is not externally authenticated or package-tested yet.")
    ];

    public static async Task VerifyOnlyAsync()
    {
        var repositoryRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("ProductRegistry__SourcePath") ?? Directory.GetCurrentDirectory());
        var artifactRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("ProductRegistry__ArtifactsPath") ?? Path.Combine(repositoryRoot, "artifacts"));
        var deliveryRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("ProductRegistry__DeliveryArtifactsPath") ?? Path.Combine(artifactRoot, "delivery-products"));
        var verified = await VerifyCandidatesAsync(repositoryRoot, deliveryRoot);
        foreach (var item in verified)
            Console.WriteLine($"verified {item.Metadata.Slug}@{item.Metadata.Version} $5.00 USD sha256={item.Sha256} path={item.ArtifactRelativePath}; malware-scan={item.MalwareScanStatus}");
        Console.WriteLine($"All {verified.Count} delivery candidates passed checksum, archive safety, metadata, documentation and acceptance-report validation.");
    }

    public static async Task<int> SeedAsync()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Delivery candidates can only be registered in the Development environment.");

        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Set ConnectionStrings__Postgres to register delivery candidates.");

        var repositoryRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("ProductRegistry__SourcePath") ?? Directory.GetCurrentDirectory());
        var artifactRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("ProductRegistry__ArtifactsPath") ?? Path.Combine(repositoryRoot, "artifacts"));
        var deliveryRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("ProductRegistry__DeliveryArtifactsPath") ?? Path.Combine(artifactRoot, "delivery-products"));
        var verified = await VerifyCandidatesAsync(repositoryRoot, deliveryRoot);

        var options = new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(connectionString).Options;
        await using var db = new PlatformDbContext(options);
        if (!await db.Database.CanConnectAsync())
            throw new InvalidOperationException("PostgreSQL is not reachable; no delivery candidate records were written.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var now = DateTimeOffset.UtcNow;

        foreach (var item in verified)
        {
            var product = await db.Products.SingleOrDefaultAsync(x => x.Slug == item.Metadata.Slug);
            if (product is null)
            {
                product = new ProductRecord
                {
                    Id = Guid.NewGuid(), Slug = item.Metadata.Slug, Name = item.Metadata.Name,
                    Description = item.Metadata.Problem, CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.Products.Add(product);
                await db.SaveChangesAsync();
            }
            else if (product.Name != item.Metadata.Name || product.Description != item.Metadata.Problem)
            {
                throw new InvalidOperationException($"Existing product '{item.Metadata.Slug}' differs; no existing record was overwritten.");
            }

            var release = await db.ProductReleases.SingleOrDefaultAsync(x =>
                x.ProductId == product.Id && x.Version == item.Metadata.Version);
            if (release is null)
            {
                release = new ProductRelease
                {
                    Id = Guid.NewGuid(), ProductId = product.Id, Version = item.Metadata.Version,
                    ManifestJson = item.ListingMetadataJson, ArtifactSha256 = item.Sha256,
                    ArtifactRelativePath = item.ArtifactRelativePath, Status = "pending-review", CreatedAtUtc = now
                };
                db.ProductReleases.Add(release);
            }
            else if (!string.Equals(release.ArtifactSha256, item.Sha256, StringComparison.OrdinalIgnoreCase) ||
                     release.ArtifactRelativePath != item.ArtifactRelativePath || !JsonMatches(release.ManifestJson, item.ListingMetadataJson))
            {
                throw new InvalidOperationException($"Existing release '{item.Metadata.Slug}@{item.Metadata.Version}' differs; it was not changed.");
            }

            var listing = await db.CatalogueListings.SingleOrDefaultAsync(x => x.ProductId == product.Id);
            if (listing is null)
            {
                listing = new CatalogueListing
                {
                    Id = Guid.NewGuid(), ProductId = product.Id, Category = item.Candidate.Category,
                    Summary = item.Metadata.Summary, PriceMinorUnits = 500, Currency = "USD",
                    IsPublished = false, SortOrder = 100, CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.CatalogueListings.Add(listing);
            }
            // Existing listing fields and publication state are intentionally left untouched on reruns.
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine($"Registered {verified.Count} verified delivery candidates as unpublished pending-review records; no product was published.");
        foreach (var item in verified)
            Console.WriteLine($"{item.Metadata.Slug}@{item.Metadata.Version} $5.00 USD sha256={item.Sha256} path={item.ArtifactRelativePath} scan={item.MalwareScanStatus} status=pending-review");
        return verified.Count;
    }

    private static async Task<List<VerifiedCandidate>> VerifyCandidatesAsync(string repositoryRoot, string deliveryRoot)
    {
        var inspector = new ProductPackageInspector();
        var verified = new List<VerifiedCandidate>(Candidates.Length);
        foreach (var candidate in Candidates)
            verified.Add(await VerifyCandidateAsync(candidate, repositoryRoot, deliveryRoot, inspector));
        return verified;
    }

    private static async Task<VerifiedCandidate> VerifyCandidateAsync(
        Candidate candidate, string repositoryRoot, string deliveryRoot, ProductPackageInspector inspector)
    {
        var sourceDirectory = SafePath(repositoryRoot, Path.Combine("products", candidate.SourceDirectory));
        var metadataPath = Path.Combine(sourceDirectory, "PRODUCT.json");
        var metadata = JsonSerializer.Deserialize<ProductMetadata>(await File.ReadAllTextAsync(metadataPath), JsonOptions)
            ?? throw new InvalidDataException($"Product metadata is invalid: {metadataPath}");
        if (!System.Text.RegularExpressions.Regex.IsMatch(metadata.Version, "^[0-9]+\\.[0-9]+\\.[0-9]+(?:-[0-9A-Za-z.-]+)?(?:\\+[0-9A-Za-z.-]+)?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant) ||
            metadata.Status != "tested-candidate-unpublished" ||
            metadata.RecommendedPrice is null || metadata.RecommendedPrice.Amount != "5.00" ||
            metadata.RecommendedPrice.Currency != "USD" || metadata.RecommendedPrice.Active)
            throw new InvalidDataException($"Candidate metadata must be a semantic-versioned inactive $5.00 USD unpublished candidate: {metadata.Slug}");

        var archiveName = $"{metadata.Slug}-{metadata.Version}.zip";
        var artifact = SafePath(deliveryRoot, archiveName);
        var fileInfo = new FileInfo(artifact);
        if (!fileInfo.Exists || fileInfo.LinkTarget is not null || (fileInfo.Attributes & FileAttributes.ReparsePoint) != 0 || fileInfo.Length <= 0)
            throw new FileNotFoundException($"Verified candidate package is missing: {archiveName}");
        var directory = new DirectoryInfo(deliveryRoot);
        if (!directory.Exists || directory.LinkTarget is not null || (directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("The delivery artifact directory must exist and must not be a symbolic link.");
        var relativePath = $"delivery-products/{archiveName}";

        var checksumFile = Path.Combine(deliveryRoot, "SHA256SUMS");
        var expectedHash = (await File.ReadAllLinesAsync(checksumFile))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length == 2 && parts[1] == archiveName)
            .Select(parts => parts[0])
            .SingleOrDefault();
        if (expectedHash is null || expectedHash.Length != 64 || expectedHash.Any(character => !Uri.IsHexDigit(character)))
            throw new InvalidDataException($"SHA256SUMS does not contain one valid checksum for {archiveName}.");

        await using var stream = File.OpenRead(artifact);
        var sha256 = Convert.ToHexString(await SHA256.HashDataAsync(stream)).ToLowerInvariant();
        if (!string.Equals(expectedHash, sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Package checksum does not match SHA256SUMS: {archiveName}");
        stream.Position = 0;
        var manifest = new ProductManifest("1.0", metadata.Slug, metadata.Version, metadata.Name, metadata.Summary,
            candidate.Category, "zip", archiveName, sha256);
        var inspection = await inspector.InspectAsync(manifest, stream);
        if (!inspection.IsValid)
            throw new InvalidDataException($"Candidate package failed bounded archive validation: {metadata.Slug}: {string.Join("; ", inspection.Errors)}");

        var sbomName = $"{metadata.Slug}-{metadata.Version}.spdx.json";
        var sbomRelativePath = Path.Combine("sbom", sbomName);
        var sbomPath = SafePath(deliveryRoot, sbomRelativePath);
        var sbomInfo = new FileInfo(sbomPath);
        if (!sbomInfo.Exists || sbomInfo.LinkTarget is not null || (sbomInfo.Attributes & FileAttributes.ReparsePoint) != 0 || sbomInfo.Length <= 0)
            throw new FileNotFoundException($"Verified candidate SPDX SBOM is missing or unsafe: {sbomName}");
        var sbomExpectedHash = (await File.ReadAllLinesAsync(checksumFile))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length == 2 && parts[1] == sbomName)
            .Select(parts => parts[0])
            .SingleOrDefault();
        await using var sbomStream = File.OpenRead(sbomPath);
        var sbomHash = Convert.ToHexString(await SHA256.HashDataAsync(sbomStream)).ToLowerInvariant();
        if (sbomExpectedHash is null || !string.Equals(sbomExpectedHash, sbomHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SPDX SBOM checksum does not match SHA256SUMS: {sbomName}");
        sbomStream.Position = 0;
        var sbomFileHashes = new Dictionary<string, string>(StringComparer.Ordinal);
        using (var sbom = await JsonDocument.ParseAsync(sbomStream))
        {
            var root = sbom.RootElement;
            if (!root.TryGetProperty("spdxVersion", out var spdxVersion) || spdxVersion.GetString() != "SPDX-2.3" ||
                !root.TryGetProperty("packages", out var packages) || packages.GetArrayLength() != 1 ||
                !root.TryGetProperty("files", out var files) || files.GetArrayLength() == 0)
                throw new InvalidDataException($"SPDX SBOM has an invalid product document structure: {sbomName}");
            var sbomPackage = packages[0];
            if (!sbomPackage.TryGetProperty("name", out var sbomProductName) || sbomProductName.GetString() != metadata.Slug ||
                !sbomPackage.TryGetProperty("versionInfo", out var sbomVersion) || sbomVersion.GetString() != metadata.Version ||
                !sbomPackage.TryGetProperty("checksums", out var sbomChecksums) ||
                !sbomChecksums.EnumerateArray().Any(item => item.TryGetProperty("algorithm", out var algorithm) && algorithm.GetString() == "SHA256" &&
                    item.TryGetProperty("checksumValue", out var checksum) && checksum.GetString() == sha256))
                throw new InvalidDataException($"SPDX SBOM does not identify the exact product archive: {sbomName}");

            foreach (var file in files.EnumerateArray())
            {
                if (!file.TryGetProperty("fileName", out var fileNameElement) || fileNameElement.ValueKind != JsonValueKind.String)
                    throw new InvalidDataException($"SPDX SBOM has a file without a name: {sbomName}");
                var fileName = fileNameElement.GetString()!;
                if (!fileName.StartsWith('/'))
                    throw new InvalidDataException($"SPDX SBOM file names must be absolute archive paths: {sbomName}");
                var checksums = file.TryGetProperty("checksums", out var fileChecksums) && fileChecksums.ValueKind == JsonValueKind.Array
                    ? fileChecksums.EnumerateArray().Where(item => item.TryGetProperty("algorithm", out var algorithm) && algorithm.GetString() == "SHA256" &&
                        item.TryGetProperty("checksumValue", out var checksum) && checksum.ValueKind == JsonValueKind.String)
                        .Select(item => item.GetProperty("checksumValue").GetString()!).ToArray()
                    : [];
                if (checksums.Length != 1 || checksums[0].Length != 64 || checksums[0].Any(character => !Uri.IsHexDigit(character)) ||
                    !sbomFileHashes.TryAdd(fileName[1..], checksums[0]))
                    throw new InvalidDataException($"SPDX SBOM has an invalid or duplicate file checksum: {sbomName}");
            }
        }

        var acceptanceName = $"{metadata.Slug}-{metadata.Version}.json";
        var acceptanceRelativePath = Path.Combine("acceptance", acceptanceName);
        var acceptancePath = SafePath(deliveryRoot, acceptanceRelativePath);
        var acceptanceInfo = new FileInfo(acceptancePath);
        if (!acceptanceInfo.Exists || acceptanceInfo.LinkTarget is not null || (acceptanceInfo.Attributes & FileAttributes.ReparsePoint) != 0 || acceptanceInfo.Length <= 0)
            throw new FileNotFoundException($"Package acceptance report is missing or unsafe: {acceptanceName}");
        var acceptanceExpectedHash = (await File.ReadAllLinesAsync(checksumFile))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length == 2 && parts[1] == acceptanceName)
            .Select(parts => parts[0])
            .SingleOrDefault();
        await using var acceptanceStream = File.OpenRead(acceptancePath);
        var acceptanceHash = Convert.ToHexString(await SHA256.HashDataAsync(acceptanceStream)).ToLowerInvariant();
        if (acceptanceExpectedHash is null || !string.Equals(acceptanceExpectedHash, acceptanceHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Acceptance report checksum does not match SHA256SUMS: {acceptanceName}");
        acceptanceStream.Position = 0;
        var acceptanceStatus = "NOT_VERIFIED";
        var malwareScanStatus = "not-configured";
        JsonElement malwareScanEvidence = default;
        using (var acceptance = await JsonDocument.ParseAsync(acceptanceStream))
        {
            var root = acceptance.RootElement;
            acceptanceStatus = root.TryGetProperty("overallStatus", out var overallStatusValue) && overallStatusValue.ValueKind == JsonValueKind.String
                ? overallStatusValue.GetString()! : "NOT_VERIFIED";
            if (!root.TryGetProperty("productId", out var reportProduct) || reportProduct.GetString() != metadata.Slug ||
                !root.TryGetProperty("productVersion", out var reportVersion) || reportVersion.GetString() != metadata.Version ||
                !root.TryGetProperty("verificationLevel", out var verificationLevel) || verificationLevel.GetString() != "PACKAGE_VALIDATED" ||
                !root.TryGetProperty("archiveSha256", out var reportDigest) || reportDigest.GetString() != sha256 ||
                acceptanceStatus == "REJECTED" || acceptanceStatus == "NOT_VERIFIED" ||
                !root.TryGetProperty("checks", out var acceptanceChecks) || acceptanceChecks.ValueKind != JsonValueKind.Array ||
                !acceptanceChecks.EnumerateArray().Any(item => item.TryGetProperty("ruleId", out var rule) && rule.GetString() == "PACKAGE-CLEAN-INSTALL" &&
                    item.TryGetProperty("status", out var testStatus) && testStatus.GetString() == "PASSED") ||
                acceptanceChecks.EnumerateArray().Any(item => item.TryGetProperty("status", out var status) && status.GetString() == "FAILED"))
                throw new InvalidDataException($"Package acceptance report is missing extracted-package test evidence or contains failed mandatory checks: {acceptanceName}");
            var malwareCheck = acceptanceChecks.EnumerateArray().FirstOrDefault(item =>
                item.TryGetProperty("ruleId", out var rule) && rule.GetString() == "SEC-MALWARE-SCAN");
            if (malwareCheck.ValueKind == JsonValueKind.Object &&
                malwareCheck.TryGetProperty("status", out var scanStatus) && scanStatus.GetString() == "PASSED" &&
                malwareCheck.TryGetProperty("evidence", out var scanEvidence) &&
                scanEvidence.TryGetProperty("results", out var scanResults) && scanResults.ValueKind == JsonValueKind.Array &&
                scanResults.EnumerateArray().Any(item =>
                    item.TryGetProperty("status", out var targetStatus) && targetStatus.GetString() == "PASSED" &&
                    item.TryGetProperty("file", out var targetFile) && targetFile.GetString() == Path.GetFileName(artifact) &&
                    item.TryGetProperty("evidence", out var targetEvidence) &&
                    targetEvidence.TryGetProperty("sha256", out var scanHash) && scanHash.GetString() == sha256 &&
                    targetEvidence.TryGetProperty("sha256AfterScan", out var scanHashAfter) && scanHashAfter.GetString() == sha256 &&
                    targetEvidence.TryGetProperty("version", out var scannerVersion) &&
                    scannerVersion.GetString() is { } versionText && versionText.StartsWith("ClamAV ", StringComparison.Ordinal) &&
                    targetEvidence.TryGetProperty("signatureDateUtc", out var signatureDate) && signatureDate.ValueKind == JsonValueKind.String &&
                    targetEvidence.TryGetProperty("scanTimestampUtc", out var scanTimestamp) && scanTimestamp.ValueKind == JsonValueKind.String))
            {
                malwareScanStatus = "passed";
                malwareScanEvidence = scanEvidence.Clone();
            }
        }

        await using (var zipStream = File.OpenRead(artifact))
        using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
        {
            var packageRoot = metadata.Slug + "/";
            var required = new[] { "PRODUCT.json", "README.md", "INSTALLATION.md", "USAGE.md", "CONFIGURATION.md", "TROUBLESHOOTING.md", "SECURITY.md", "CHANGELOG.md", "VERSION", "preview.svg", metadata.Entrypoint }
                .Select(path => packageRoot + path).ToArray();
            var entries = archive.Entries.Select(entry => entry.FullName).ToHashSet(StringComparer.Ordinal);
            var missing = required.Where(path => !entries.Contains(path)).ToArray();
            if (missing.Length > 0)
                throw new InvalidDataException($"Candidate package is missing required deliverables: {metadata.Slug}: {string.Join(", ", missing)}");
            var archiveFiles = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in archive.Entries.Where(entry => !entry.FullName.EndsWith('/')))
            {
                if (!entry.FullName.StartsWith(packageRoot, StringComparison.Ordinal))
                    throw new InvalidDataException($"Candidate package contains a file outside its product root: {entry.FullName}");
                await using var entryStream = entry.Open();
                archiveFiles[entry.FullName] = Convert.ToHexString(await SHA256.HashDataAsync(entryStream)).ToLowerInvariant();
            }
            if (sbomFileHashes.Count != archiveFiles.Count || sbomFileHashes.Any(item =>
                    !archiveFiles.TryGetValue(item.Key, out var hash) || !string.Equals(item.Value, hash, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"SPDX SBOM file inventory does not match package entries and SHA-256 values: {sbomName}");
            var embeddedMetadata = archive.GetEntry(packageRoot + "PRODUCT.json")!;
            await using var metadataStream = embeddedMetadata.Open();
            var packageMetadata = await JsonSerializer.DeserializeAsync<ProductMetadata>(metadataStream, JsonOptions)
                ?? throw new InvalidDataException($"Package metadata is invalid: {metadata.Slug}");
            if (packageMetadata.Slug != metadata.Slug || packageMetadata.Name != metadata.Name ||
                packageMetadata.Version != metadata.Version || packageMetadata.Problem != metadata.Problem)
                throw new InvalidDataException($"Embedded product metadata does not match the repository record: {metadata.Slug}");
        }

        var enrichedMetadata = JsonSerializer.Serialize(new
        {
            product = metadata,
            marketplace = new
            {
                candidate.TargetUsers,
                features = candidate.Features,
                requirements = candidate.Requirements,
                documentation = new[] { "README.md", "INSTALLATION.md", "USAGE.md", "CONFIGURATION.md", "TROUBLESHOOTING.md", "SECURITY.md", "CHANGELOG.md" },
                preview = "preview.svg",
                price = new { amountMinorUnits = 500, currency = "USD" },
                reviewStatus = "pending-review"
            },
            security = new
            {
                archiveValidation = "passed",
                sha256 = sha256,
                acceptanceStatus,
                acceptanceReportReference = $"delivery-products/{acceptanceRelativePath.Replace('\\', '/')}",
                acceptanceReportSha256 = acceptanceHash,
                sbomStatus = "generated",
                sbomReference = $"delivery-products/{sbomRelativePath.Replace('\\', '/')}",
                malwareScanStatus,
                malwareScanEvidence = malwareScanEvidence.ValueKind == JsonValueKind.Object ? malwareScanEvidence : (JsonElement?)null,
                note = malwareScanStatus == "passed" ? null : "No current hash-bound clean ClamAV scan is recorded; approval remains blocked."
            }
        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

        return new VerifiedCandidate(candidate, metadata, sha256, relativePath, malwareScanStatus, enrichedMetadata);
    }

    private static string SafePath(string root, string relative)
    {
        if (Path.IsPathRooted(relative)) throw new InvalidDataException("Product paths must be relative.");
        var fullRoot = Path.GetFullPath(root);
        var full = Path.GetFullPath(Path.Combine(fullRoot, relative));
        var prefix = fullRoot.EndsWith(Path.DirectorySeparatorChar) ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidDataException("Product path escaped its configured root.");
        return full;
    }

    private static bool JsonMatches(string existing, string expected)
    {
        try
        {
            return JsonNode.DeepEquals(JsonNode.Parse(existing), JsonNode.Parse(expected));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed record Candidate(string SourceDirectory, string Category, string TargetUsers, string[] Features, string Requirements);
    private sealed record VerifiedCandidate(Candidate Candidate, ProductMetadata Metadata, string Sha256,
        string ArtifactRelativePath, string MalwareScanStatus, string ListingMetadataJson);
    private sealed record ProductMetadata(string Slug, string Name, string Version, string Status, string Problem, string Summary,
        string[] Technologies, string[] Platforms, string[] Dependencies,
        [property: JsonPropertyName("recommended_price")] RecommendedPrice? RecommendedPrice,
        string Preview, string Entrypoint, string License);
    private sealed record RecommendedPrice(string Amount, string Currency, bool Active);
}
