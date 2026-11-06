using System.Text.Json;

namespace EngineeringProducts.ProductFactory.Worker;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length != 3 || args[0] is "-h" or "--help")
        {
            Console.Error.WriteLine(
                "Usage: EngineeringProducts.ProductFactory.Worker <source-directory> <request.json> <output-directory>");
            return args.Length == 1 && args[0] is "-h" or "--help" ? 0 : 2;
        }

        try
        {
            var requestJson = await File.ReadAllTextAsync(args[1]);
            var request = JsonSerializer.Deserialize<ProductBuildRequest>(requestJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidOperationException("Build request JSON was empty.");

            var inspector = new EngineeringProducts.Api.Products.Factory.ProductPackageInspector();
            var builder = new DeterministicProductPackageBuilder(inspector);
            var result = await builder.BuildAsync(args[0], args[2], request);

            Console.WriteLine(JsonSerializer.Serialize(new
            {
                result.ArtifactPath,
                result.ManifestPath,
                result.Sha256,
                result.PackageBytes,
                result.FileCount,
                result.Manifest
            }, new JsonSerializerOptions { WriteIndented = true }));

            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Product build failed: {exception.Message}");
            return 1;
        }
    }
}
