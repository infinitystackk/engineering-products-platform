using System.Text.Json;
using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.ProductFactory.Worker;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var seedDemo = args.Length > 0 && args[0] == "--seed-demo";
        var seedDeliveryCandidates = args.Length == 1 && args[0] == "--seed-delivery-candidates";
        var verifyDeliveryCandidates = args.Length == 1 && args[0] == "--verify-delivery-candidates";
        if (seedDeliveryCandidates || verifyDeliveryCandidates)
        {
            try
            {
                if (seedDeliveryCandidates) await DeliveryCandidateSeeder.SeedAsync();
                else await DeliveryCandidateSeeder.VerifyOnlyAsync();
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"Delivery candidate registration failed: {exception.Message}");
                return 1;
            }
        }
        var expectedArgs = seedDemo ? 4 : 3;
        if (args.Length != expectedArgs || (args.Length == 1 && args[0] is "-h" or "--help"))
        {
            Console.Error.WriteLine(seedDemo
                ? "Usage: EngineeringProducts.ProductFactory.Worker --seed-demo <source-directory> <request.json> <output-directory>"
                : "Usage: EngineeringProducts.ProductFactory.Worker <source-directory> <request.json> <output-directory>");
            return args.Length == 1 && args[0] is "-h" or "--help" ? 0 : 2;
        }

        try
        {
            var offset = seedDemo ? 1 : 0;
            var requestJson = await File.ReadAllTextAsync(args[offset + 1]);
            var request = JsonSerializer.Deserialize<ProductBuildRequest>(requestJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidOperationException("Build request JSON was empty.");

            var inspector = new EngineeringProducts.Api.Products.Factory.ProductPackageInspector();
            var builder = new DeterministicProductPackageBuilder(inspector);
            var result = await builder.BuildAsync(args[offset], args[offset + 2], request);

            if (seedDemo)
                await DemoCatalogueSeeder.SeedAsync(request, result);

            Console.WriteLine(JsonSerializer.Serialize(new
            {
                result.ArtifactPath,
                result.ManifestPath,
                result.Sha256,
                result.PackageBytes,
                result.FileCount,
                result.Manifest,
                CatalogueSeeded = seedDemo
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
