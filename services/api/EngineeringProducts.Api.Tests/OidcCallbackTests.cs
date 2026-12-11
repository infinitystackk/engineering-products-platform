using System.Net;
using System.Security.Claims;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class OidcCallbackTests
{
    private const string ExternalCookie = OidcIdentitySettings.ExternalCookieScheme;
    private static readonly PlatformUser TestUser = new()
    {
        Id = Guid.Parse("2b172b3b-2ac3-40df-8508-bc7f74b04dda"),
        TenantId = Guid.Parse("9c8f249f-5842-41b7-9598-0eea42ef163f"),
        Email = "oidc-user@example.test",
        NormalizedEmail = "OIDC-USER@EXAMPLE.TEST",
        DisplayName = "OIDC User",
        PasswordHash = string.Empty,
        TenantRole = "tenant-admin",
        CreatedAtUtc = DateTimeOffset.UtcNow,
        UpdatedAtUtc = DateTimeOffset.UtcNow
    };

    [Fact]
    public async Task Valid_external_identity_issues_a_secure_local_session()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/identity/oidc/complete?returnUrl=%2Fconsole");
        request.Headers.Add("Cookie", ExternalCookieHeader(factory, ExternalTicket()));

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/console", response.Headers.Location?.OriginalString);
        var session = Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("engineering_platform_session=", StringComparison.Ordinal));
        Assert.Contains("httponly", session, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", session, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", session, StringComparison.OrdinalIgnoreCase);
        var token = session.Split(';', 2)[0].Split('=', 2)[1];
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.ToDictionary(claim => claim.Type, claim => claim.Value);
        Assert.Equal(TestUser.Id.ToString(), claims[JwtRegisteredClaimNames.Sub]);
        Assert.Equal(TestUser.TenantId.ToString(), claims[JwtSessionIssuer.TenantIdClaim]);
        Assert.Equal(TestUser.TenantRole, claims[JwtSessionIssuer.TenantRoleClaim]);
    }

    [Fact]
    public async Task Callback_rejects_external_or_open_redirect_return_paths()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var missing = await client.GetAsync("/api/identity/oidc/complete?returnUrl=%2Fconsole");
        var external = await client.GetAsync("/api/identity/oidc/complete?returnUrl=%2F%2Fevil.example");

        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, external.StatusCode);
    }

    [Fact]
    public async Task Callback_rejects_a_malformed_external_cookie_ticket()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/identity/oidc/complete?returnUrl=%2Faccount");
        request.Headers.Add("Cookie", $"{CookieOptions(factory).Cookie.Name}=not-a-valid-ticket");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Callback_rejects_an_expired_external_cookie_ticket()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/identity/oidc/complete?returnUrl=%2Faccount");
        request.Headers.Add("Cookie", ExternalCookieHeader(factory, ExternalTicket(DateTimeOffset.UtcNow.AddMinutes(-1))));

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Jwt:SigningKey"] = "test-only-signing-secret-at-least-32-bytes-long",
                ["Authentication:Oidc:Authority"] = "https://identity.example.test/tenant",
                ["Authentication:Oidc:ClientId"] = "epp-test-client",
                ["Authentication:Oidc:RedirectUri"] = "https://api.example.test/api/identity/oidc/callback",
                ["ConnectionStrings:Postgres"] = "Host=localhost;Database=unused;Username=test;Password=test"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IOidcAccountService>();
                services.AddSingleton<IOidcAccountService>(new FakeOidcAccountService(TestUser));
            });
        });

    private static CookieAuthenticationOptions CookieOptions(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(ExternalCookie);

    private static string ExternalCookieHeader(WebApplicationFactory<Program> factory, AuthenticationTicket ticket) =>
        $"{CookieOptions(factory).Cookie.Name}={TicketFormat(factory).Protect(ticket)}";

    private static ISecureDataFormat<AuthenticationTicket> TicketFormat(WebApplicationFactory<Program> factory) =>
        CookieOptions(factory).TicketDataFormat ?? throw new InvalidOperationException("OIDC cookie ticket protection was not configured.");

    private static AuthenticationTicket ExternalTicket(DateTimeOffset? expires = null)
    {
        var now = DateTimeOffset.UtcNow;
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("epp_oidc_issuer", "https://identity.example.test/tenant"),
            new Claim("sub", "provider-user-123"),
            new Claim("email", TestUser.Email),
            new Claim("email_verified", "true"),
            new Claim("name", TestUser.DisplayName)
        ], ExternalCookie));
        return new AuthenticationTicket(principal, new AuthenticationProperties
        {
            IssuedUtc = now,
            ExpiresUtc = expires ?? now.AddMinutes(5)
        }, ExternalCookie);
    }

    private sealed class FakeOidcAccountService(PlatformUser user) : IOidcAccountService
    {
        public Task<PlatformUser> FindOrProvisionAsync(ClaimsPrincipal principal, CancellationToken cancellationToken) =>
            Task.FromResult(user);
    }
}
