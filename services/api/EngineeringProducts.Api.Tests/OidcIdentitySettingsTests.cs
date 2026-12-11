using EngineeringProducts.Api.Identity.Application;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class OidcIdentitySettingsTests
{
    [Fact]
    public void Missing_oidc_configuration_leaves_oidc_disabled()
    {
        var configuration = new ConfigurationBuilder().Build();

        Assert.Null(OidcIdentitySettings.Read(configuration));
    }

    [Fact]
    public void Valid_configuration_uses_a_non_provider_specific_callback()
    {
        var configuration = Configuration(new Dictionary<string, string?>
        {
            ["Authentication:Oidc:Authority"] = "https://identity.example.test/tenant/v2.0",
            ["Authentication:Oidc:ClientId"] = "epp-marketplace",
            ["Authentication:Oidc:RedirectUri"] = "https://api.example.test/api/identity/oidc/callback"
        });

        var settings = OidcIdentitySettings.Read(configuration);

        Assert.NotNull(settings);
        Assert.Equal("https://identity.example.test/tenant/v2.0", settings.Authority);
        Assert.Equal("epp-marketplace", settings.ClientId);
        Assert.Equal("/api/identity/oidc/callback", settings.CallbackPath);
        Assert.Equal("https://api.example.test/api/identity/oidc/callback", settings.RedirectUri);
        Assert.Null(settings.ClientSecret);
    }

    [Theory]
    [InlineData("http://identity.example.test", "client")]
    [InlineData("not-a-url", "client")]
    [InlineData("https://identity.example.test", "")]
    public void Invalid_or_partial_configuration_fails_closed(string authority, string clientId)
    {
        var configuration = Configuration(new Dictionary<string, string?>
        {
            ["Authentication:Oidc:Authority"] = authority,
            ["Authentication:Oidc:ClientId"] = clientId
        });

        Assert.Throws<InvalidOperationException>(() => OidcIdentitySettings.Read(configuration));
    }

    [Theory]
    [InlineData("http://api.example.test/api/identity/oidc/callback")]
    [InlineData("https://api.example.test/another/path")]
    [InlineData("https://user:password@api.example.test/api/identity/oidc/callback")]
    public void Redirect_uri_must_be_https_and_match_callback_path(string redirectUri)
    {
        var configuration = Configuration(new Dictionary<string, string?>
        {
            ["Authentication:Oidc:Authority"] = "https://identity.example.test",
            ["Authentication:Oidc:ClientId"] = "epp-marketplace",
            ["Authentication:Oidc:RedirectUri"] = redirectUri
        });

        Assert.Throws<InvalidOperationException>(() => OidcIdentitySettings.Read(configuration));
    }

    [Theory]
    [InlineData("//attacker.example")]
    [InlineData("relative/callback")]
    [InlineData("/callback?next=attacker")]
    [InlineData("/callback\\\\attacker")]
    public void Invalid_callback_paths_fail_closed(string callbackPath)
    {
        var configuration = Configuration(new Dictionary<string, string?>
        {
            ["Authentication:Oidc:Authority"] = "https://identity.example.test",
            ["Authentication:Oidc:ClientId"] = "epp-marketplace",
            ["Authentication:Oidc:CallbackPath"] = callbackPath
        });

        Assert.Throws<InvalidOperationException>(() => OidcIdentitySettings.Read(configuration));
    }

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
