using System.Text.Json;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.Api.Products.Storage;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Products.Application;

public sealed record CreateProductRequest(string Slug, string Name, string Description);
public sealed record ProductDraftResponse(Guid Id, string Slug, string Name, string LifecycleStatus);
public sealed record ProductReleaseResponse(Guid Id, Guid ProductId, string Version, string Status, string Sha256, long ArtifactBytes);
public sealed record ProductCommandResult<T>(T? Value, IReadOnlyList<string> Errors, bool NotFound = false, bool Conflict = false, bool TooLarge = false)
{
    public bool Succeeded => Value is not null && Errors.Count == 0 && !NotFound && !Conflict && !TooLarge;
}

public sealed class ProductPublishingService(
    PlatformDbContext dbContext,
    ProductPackageInspector packageInspector,
    ProductPackageInspectionOptions inspectionOptions,
    IProductArtifactStore artifactStore)
{
    private static readonly JsonSerializerOptions ManifestJsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };

    public async Task<ProductCommandResult<ProductDraftResponse>> CreateDraftAsync(
        CreateProductRequest request,
        string ownerSubjectId,
        CancellationToken cancellationToken)
    {
        var errors = ValidateDraft(request);
        if (errors.Count > 0)
            return new(null, errors);

        if (await dbContext.Products.AnyAsync(product => product.Slug == request.Slug, cancellationToken))
            return new(null, [], Conflict: true);

        var now = DateTimeOffset.UtcNow;
        var product = new ProductRecord
        {
            Id = Guid.NewGuid(),
            Slug = request.Slug,
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            OwnerSubjectId = ownerSubjectId,
            LifecycleStatus = "draft",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        dbContext.Products.Add(product);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return new(null, [], Conflict: true);
        }

        return new(new ProductDraftResponse(product.Id, product.Slug, product.Name, product.LifecycleStatus), []);
    }

    public async Task<ProductCommandResult<ProductReleaseResponse>> UploadVersionAsync(
        Guid productId,
        string ownerSubjectId,
        ProductManifest manifest,
        Stream package,
        CancellationToken cancellationToken)
    {
        var product = await dbContext.Products.SingleOrDefaultAsync(
            item => item.Id == productId && item.OwnerSubjectId == ownerSubjectId,
            cancellationToken);
        if (product is null)
            return new(null, [], NotFound: true);

        var manifestErrors = ProductManifestValidator.Validate(manifest).ToList();
        if (manifest.ProductSlug != product.Slug)
            manifestErrors.Add("Manifest ProductSlug must match the owned product.");
        if (manifest.PackageFormat != "zip")
            manifestErrors.Add("Vendor uploads must use ZIP package format.");
        if (manifest.Version is { Length: > 80 })
            manifestErrors.Add("Version must not exceed 80 characters.");
        if (string.IsNullOrWhiteSpace(manifest.Version) ||
            manifestErrors.Any(error => error.StartsWith("Version ", StringComparison.Ordinal)))
            return new(null, manifestErrors);
        if (await dbContext.ProductReleases.AnyAsync(
                release => release.ProductId == productId && release.Version == manifest.Version,
                cancellationToken))
            return new(null, [], Conflict: true);

        var releaseId = Guid.NewGuid();
        QuarantinedProductArtifact stored;
        try
        {
            stored = await artifactStore.StoreQuarantinedAsync(
                releaseId,
                package,
                inspectionOptions.MaxPackageBytes,
                cancellationToken);
        }
        catch (ArtifactSizeLimitExceededException)
        {
            return new(null, [], TooLarge: true);
        }
        catch (InvalidDataException exception)
        {
            return new(null, [exception.Message]);
        }

        ProductPackageInspectionResult inspection;
        await using (var quarantined = await artifactStore.OpenPrivateArtifactForValidationAsync(releaseId, cancellationToken))
            inspection = await packageInspector.InspectAsync(manifest, quarantined, cancellationToken);

        var errors = manifestErrors
            .Concat(inspection.Errors)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (!string.Equals(stored.Sha256, inspection.ActualSha256, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrEmpty(inspection.ActualSha256))
            errors = errors.Append("Quarantined artifact digest changed during validation.").ToArray();

        var release = new ProductRelease
        {
            Id = releaseId,
            ProductId = productId,
            Version = manifest.Version,
            ManifestJson = JsonSerializer.Serialize(manifest, ManifestJsonOptions),
            ArtifactSha256 = stored.Sha256,
            ArtifactStorageKey = stored.StorageKey,
            ArtifactBytes = stored.ByteLength,
            ValidationEvidenceJson = JsonSerializer.Serialize(errors, ManifestJsonOptions),
            Status = errors.Length == 0 ? "validated" : "rejected",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        dbContext.ProductReleases.Add(release);
        product.UpdatedAtUtc = DateTimeOffset.UtcNow;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return new(null, [], Conflict: true);
        }

        var response = new ProductReleaseResponse(
            release.Id, release.ProductId, release.Version, release.Status, release.ArtifactSha256, release.ArtifactBytes);
        return new(response, errors);
    }

    public async Task<ProductCommandResult<ProductReleaseResponse>> PublishAsync(
        Guid productId,
        string version,
        string publisherSubjectId,
        CancellationToken cancellationToken,
        string? vendorOwnerSubjectId = null)
    {
        var product = await dbContext.Products.SingleOrDefaultAsync(
            item => item.Id == productId && (vendorOwnerSubjectId == null || item.OwnerSubjectId == vendorOwnerSubjectId),
            cancellationToken);
        if (product is null)
            return new(null, [], NotFound: true);

        var release = await dbContext.ProductReleases.SingleOrDefaultAsync(
            item => item.ProductId == productId && item.Version == version,
            cancellationToken);
        if (release is null)
            return new(null, [], NotFound: true);
        if (release.Status != "validated")
            return new(null, [], Conflict: true);

        var manifest = JsonSerializer.Deserialize<ProductManifest>(release.ManifestJson, ManifestJsonOptions);
        if (manifest is null || release.ArtifactStorageKey != $"quarantine/{release.Id:N}.zip")
            return new(null, ["Validated release metadata or quarantine reference is invalid."]);

        ProductPackageInspectionResult inspection;
        await using (var quarantined = await artifactStore.OpenPrivateArtifactForValidationAsync(release.Id, cancellationToken))
            inspection = await packageInspector.InspectAsync(manifest, quarantined, cancellationToken);
        if (!inspection.IsValid ||
            !string.Equals(inspection.ActualSha256, release.ArtifactSha256, StringComparison.OrdinalIgnoreCase))
        {
            var errors = inspection.Errors.Count > 0
                ? inspection.Errors
                : ["Artifact digest changed after validation."];
            release.Status = "rejected";
            release.ValidationEvidenceJson = JsonSerializer.Serialize(errors, ManifestJsonOptions);
            await dbContext.SaveChangesAsync(cancellationToken);
            return new(null, errors);
        }

        var publishedKey = await artifactStore.PromoteToPrivatePublishedAsync(release.Id, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        release.ArtifactStorageKey = publishedKey;
        release.Status = "published";
        release.PublishedAtUtc = now;
        release.PublishedBySubjectId = publisherSubjectId;
        product.LifecycleStatus = "published";
        product.UpdatedAtUtc = now;

        var listing = await dbContext.CatalogueListings.SingleOrDefaultAsync(
            item => item.ProductId == productId,
            cancellationToken);
        var isOfficial = string.IsNullOrWhiteSpace(product.OwnerSubjectId);
        if (listing is null)
        {
            dbContext.CatalogueListings.Add(new CatalogueListing
            {
                Id = Guid.NewGuid(),
                ProductId = productId,
                Category = manifest.Category,
                Summary = manifest.Description,
                IsPublished = isOfficial,
                ListingType = isOfficial ? "official" : "third-party",
                SubmissionStatus = isOfficial ? "approved" : "draft",
                VendorSubjectId = product.OwnerSubjectId,
                SortOrder = 0,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
        }
        else if (listing.ListingType == "official")
        {
            listing.Category = manifest.Category;
            listing.Summary = manifest.Description;
            listing.SubmissionStatus = "approved";
            listing.IsPublished = true;
            listing.UpdatedAtUtc = now;
        }
        else
        {
            // A technical release does not bypass moderator review of a third-party listing.
            listing.UpdatedAtUtc = now;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return new(null, [], Conflict: true);
        }

        return new(new ProductReleaseResponse(
            release.Id, release.ProductId, release.Version, release.Status, release.ArtifactSha256, release.ArtifactBytes), []);
    }

    private static List<string> ValidateDraft(CreateProductRequest request)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(request.Slug) || request.Slug.Length > 120 ||
            request.Slug.Any(character => !char.IsAsciiLetterLower(character) && !char.IsAsciiDigit(character) && character != '-') ||
            request.Slug.StartsWith('-') || request.Slug.EndsWith('-') || request.Slug.Contains("--", StringComparison.Ordinal))
            errors.Add("Slug must be a lowercase kebab-case identifier of at most 120 characters.");
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160)
            errors.Add("Name is required and must not exceed 160 characters.");
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 4000)
            errors.Add("Description is required and must not exceed 4000 characters.");
        return errors;
    }
}
