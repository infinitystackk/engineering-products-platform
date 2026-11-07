using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class LocalSessionAuthenticationTests
{
    [Fact]
    public async Task Local_session_cookie_authenticates_me_and_tenant_workspace_routes()
    {
        using var factory = new LocalIdentityWebApplicationFactory();
        using var client = factory.CreateClient();

        var registration = await client.PostAsJsonAsync("/api/identity/register", new
        {
            email = $"cookie-{Guid.NewGuid():N}@example.test",
            password = "StrongPassword123!",
            displayName = "Cookie Test",
            tenantName = "Cookie Workspace"
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var setCookie = Assert.Single(registration.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        var cookie = setCookie.Split(';', 2)[0];

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/identity/me");
        meRequest.Headers.Add("Cookie", cookie);
        using var meResponse = await client.SendAsync(meRequest);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        using var workspaceRequest = new HttpRequestMessage(HttpMethod.Get, "/api/workspaces/projects");
        workspaceRequest.Headers.Add("Cookie", cookie);
        using var workspaceResponse = await client.SendAsync(workspaceRequest);
        Assert.Equal(HttpStatusCode.OK, workspaceResponse.StatusCode);

        using var bearerPrecedenceRequest = new HttpRequestMessage(HttpMethod.Get, "/api/identity/me");
        bearerPrecedenceRequest.Headers.Add("Cookie", cookie);
        bearerPrecedenceRequest.Headers.Add("Authorization", "Bearer invalid-token");
        using var bearerPrecedenceResponse = await client.SendAsync(bearerPrecedenceRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, bearerPrecedenceResponse.StatusCode);

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/identity/logout");
        logoutRequest.Headers.Add("Cookie", cookie);
        using var logoutResponse = await client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
        Assert.Contains(logoutResponse.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("engineering_platform_session=", StringComparison.Ordinal) &&
                     value.Contains("expires=", StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class LocalIdentityWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "engineering-platform-local-session-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Jwt:SigningKey"] = "local-session-test-signing-key-at-least-32-bytes",
                ["ArtifactStorage:RootPath"] = _root,
                ["Secrets:EncryptionKey"] = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA="
            }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
