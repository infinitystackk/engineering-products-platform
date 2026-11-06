using System.Text.RegularExpressions;

namespace EngineeringProducts.Api.Products.Contracts;

public static partial class ProductManifestValidator
{
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();

    [GeneratedRegex("^[0-9]+\\.[0-9]+\\.[0-9]+(?:-[0-9A-Za-z.-]+)?(?:\\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();

    [GeneratedRegex("^[a-fA-F0-9]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Pattern();

    public static IReadOnlyList<string> Validate(ProductManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var errors = new List<string>();

        if (manifest.SchemaVersion != "1.0")
            errors.Add("SchemaVersion must be 1.0.");
        if (!SlugPattern().IsMatch(manifest.ProductSlug))
            errors.Add("ProductSlug must be a lowercase kebab-case identifier.");
        if (!VersionPattern().IsMatch(manifest.Version))
            errors.Add("Version must follow semantic version syntax.");
        if (string.IsNullOrWhiteSpace(manifest.Title) || manifest.Title.Length > 160)
            errors.Add("Title is required and must not exceed 160 characters.");
        if (string.IsNullOrWhiteSpace(manifest.Description) || manifest.Description.Length > 4000)
            errors.Add("Description is required and must not exceed 4000 characters.");
        if (!SlugPattern().IsMatch(manifest.Category))
            errors.Add("Category must be a lowercase kebab-case identifier.");
        if (manifest.PackageFormat is not ("zip" or "tar.gz"))
            errors.Add("PackageFormat must be zip or tar.gz.");
        if (string.IsNullOrWhiteSpace(manifest.ArtifactFileName) ||
            manifest.ArtifactFileName != Path.GetFileName(manifest.ArtifactFileName))
            errors.Add("ArtifactFileName must be a file name without directory components.");
        if (!Sha256Pattern().IsMatch(manifest.Sha256))
            errors.Add("Sha256 must contain exactly 64 hexadecimal characters.");

        return errors;
    }
}
