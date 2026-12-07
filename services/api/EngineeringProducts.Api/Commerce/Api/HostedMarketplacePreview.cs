namespace EngineeringProducts.Api.Commerce.Api;

public static class HostedMarketplacePreview
{
    public static bool Enabled(IHostEnvironment environment, IConfiguration configuration)
    {
        if (!environment.IsEnvironment("MarketplacePreview")
            || !configuration.GetValue<bool>("Commerce:HostedPreview:Enabled"))
            return false;

        if (configuration.GetValue<bool>("Commerce:StripeSandbox:Enabled"))
            throw new InvalidOperationException("Hosted preview requires Stripe to be disabled.");
        if (!string.Equals(configuration["ProductRegistry:StorageProvider"], "AzureBlob", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(configuration["ProductRegistry:AzureBlobAccount"]))
            throw new InvalidOperationException("Hosted preview requires private Azure Blob artifact storage.");
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres")))
            throw new InvalidOperationException("Hosted preview requires a dedicated PostgreSQL connection.");
        return true;
    }
}
