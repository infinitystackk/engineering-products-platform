using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using EngineeringProducts.Api.Commerce.Api;
using Microsoft.Extensions.Configuration;
using HostingEnvironment = Microsoft.Extensions.Hosting.Internal.HostingEnvironment;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class HostedMarketplacePreviewTests
{
    [Theory]
    [InlineData("Production", true, false)]
    [InlineData("Development", true, false)]
    [InlineData("MarketplacePreview", false, false)]
    [InlineData("MarketplacePreview", true, true)]
    public void RequiresDedicatedEnvironmentAndExplicitEnablement(string environment, bool enabled, bool expected)
    {
        var configuration = CreateConfiguration("AzureBlob", false, enabled, "Host=preview.invalid");
        Assert.Equal(expected, HostedMarketplacePreview.Enabled(new HostingEnvironment { EnvironmentName = environment }, configuration));
    }

    [Theory]
    [InlineData("Local", false, "Host=preview.invalid")]
    [InlineData("AzureBlob", true, "Host=preview.invalid")]
    [InlineData("AzureBlob", false, "")]
    public void RejectsMissingIsolationPrerequisites(string storage, bool stripe, string database)
    {
        Assert.Throws<InvalidOperationException>(() => HostedMarketplacePreview.Enabled(
            new HostingEnvironment { EnvironmentName = "MarketplacePreview" },
            CreateConfiguration(storage, stripe, true, database)));
    }

    [Theory]
    [InlineData("Production", HttpStatusCode.ServiceUnavailable)]
    [InlineData("MarketplacePreview", HttpStatusCode.Unauthorized)]
    public async Task PreviewHasAuthenticatedCommerceWithoutStripe(string environment, HttpStatusCode expected)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("Authentication:Jwt:SigningKey", new string('k', 40));
            foreach (var value in CreateConfiguration("AzureBlob", false, true, "Host=preview.invalid").AsEnumerable())
                if (value.Value is not null)
                    builder.UseSetting(value.Key, value.Value);
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.Equal(expected, (await client.PostAsync("/api/commerce/purchases/sample", null)).StatusCode);
        Assert.Equal(expected, (await client.GetAsync("/api/commerce/downloads/sample")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/commerce/sandbox/stripe-events", null)).StatusCode);
    }

    private static IConfiguration CreateConfiguration(string storage, bool stripe, bool enabled, string database) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Commerce:HostedPreview:Enabled"] = enabled.ToString(),
            ["Commerce:StripeSandbox:Enabled"] = stripe.ToString(),
            ["ConnectionStrings:Postgres"] = database,
            ["ProductRegistry:StorageProvider"] = storage,
            ["ProductRegistry:AzureBlobAccount"] = "previewartifacts"
        }).Build();
}
