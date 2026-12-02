using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Commerce.Api;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Api;
using EngineeringProducts.Api.Products.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class SandboxCommerceTests
{
    private const string HookSecret = "whsec_sandbox_test_fixture";
    private const string Prefix = "Commerce:StripeSandbox:";

    [Fact]
    public async Task Sandbox_checkout_requires_verified_events_and_refunds_reverse_fees_once()
    {
        var folder = Directory.CreateTempSubdirectory("sandbox-artifact-");
        try
        {
            var slug = $"sandbox-{Guid.NewGuid():N}";
            var productId = Guid.NewGuid();
            var releaseId = Guid.NewGuid();
            var now = DateTimeOffset.UtcNow;
            var artifact = Encoding.UTF8.GetBytes("sandbox test artifact bytes");
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "package.zip"), artifact);
            using var root = new WebApplicationFactory<Program>();
            using var factory = root.WithWebHostBuilder(host =>
            {
                host.UseEnvironment("Development");
                host.UseSetting("Authentication:Jwt:SigningKey", "sandbox-test-signing-secret-at-least-32-bytes");
                host.UseSetting(Prefix + "Enabled", "true");
                host.UseSetting(Prefix + "AllowLocalTestArtifacts", "true");
                host.UseSetting(Prefix + "SecretKey", "sk_test_fixture");
                host.UseSetting(Prefix + "WebhookSecret", HookSecret);
                host.UseSetting(Prefix + "StorefrontOrigin", "https://store.example.test");
                host.UseSetting("ProductRegistry:DeliveryArtifactsPath", folder.FullName);
                host.ConfigureTestServices(services =>
                    services.AddHttpClient<EngineeringProducts.Api.Commerce.Application.StripeSandboxPayments>()
                        .ConfigurePrimaryHttpMessageHandler(() => new StripeFixture()));
            });
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                db.Products.Add(new ProductRecord { Id = productId, Slug = slug, Name = "Test package",
                    Description = "Test", CreatedAtUtc = now, UpdatedAtUtc = now });
                db.ProductReleases.Add(new ProductRelease { Id = releaseId, ProductId = productId, Version = "1.0.0",
                    ManifestJson = "{}", ArtifactSha256 = Convert.ToHexString(SHA256.HashData(artifact)),
                    ArtifactRelativePath = "delivery-products/package.zip", Status = "published",
                    CreatedAtUtc = now, PublishedAtUtc = now });
                db.CatalogueListings.Add(new CatalogueListing { Id = Guid.NewGuid(), ProductId = productId,
                    Category = "tests", Summary = "Package", PriceMinorUnits = 1299, Currency = "USD",
                    IsPublished = true, CreatedAtUtc = now, UpdatedAtUtc = now });
                await db.SaveChangesAsync();
            }

            var buyer = await Register(client);
            var other = await Register(client);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Request(client, HttpMethod.Post,
                $"/api/commerce/sandbox/checkout/{slug}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Request(client, HttpMethod.Get,
                "/api/commerce/sandbox/admin/orders", other.Cookie)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Request(client, HttpMethod.Get,
                $"/api/commerce/downloads/{slug}", buyer.Cookie)).StatusCode);
            using var checkout = await Request(client, HttpMethod.Post, $"/api/commerce/sandbox/checkout/{slug}", buyer.Cookie);
            Assert.Equal(HttpStatusCode.OK, checkout.StatusCode);
            using var response = JsonDocument.Parse(await checkout.Content.ReadAsStringAsync());
            var orderId = response.RootElement.GetProperty("orderId").GetGuid();
            Assert.Equal($"https://checkout.stripe.com/c/pay/cs_test_{orderId:N}", response.RootElement.GetProperty("checkoutUrl").GetString());
            var suffix = orderId.ToString("N");
            var completed = Payment(suffix, orderId, "completed", "paid");
            Assert.Equal(HttpStatusCode.BadRequest, (await Event(client, completed, tampered: true)).StatusCode);

            using var changedRates = factory.WithWebHostBuilder(host =>
                host.UseSetting("Commerce:Fees:PlatformBasisPoints", "1500"));
            using var callbackHost = changedRates.CreateClient();
            var delivered = await Task.WhenAll(Event(callbackHost, completed), Event(callbackHost, completed));
            Assert.All(delivered, result => Assert.Equal(HttpStatusCode.NoContent, result.StatusCode));
            var late = Payment(suffix + "late", orderId, "expired", "unpaid");
            Assert.Equal(HttpStatusCode.NoContent, (await Event(client, late)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Request(client, HttpMethod.Get,
                $"/api/commerce/downloads/{slug}", other.Cookie)).StatusCode);
            using var download = await Request(client, HttpMethod.Get, $"/api/commerce/downloads/{slug}", buyer.Cookie);
            Assert.Equal(artifact, await download.Content.ReadAsByteArrayAsync());
            using var failedCheckout = await Request(client, HttpMethod.Post,
                $"/api/commerce/sandbox/checkout/{slug}", other.Cookie);
            Assert.Equal(HttpStatusCode.OK, failedCheckout.StatusCode);
            using var failedPayload = JsonDocument.Parse(await failedCheckout.Content.ReadAsStringAsync());
            var failedOrder = failedPayload.RootElement.GetProperty("orderId").GetGuid();
            Assert.Equal(HttpStatusCode.NoContent,
                (await Event(client, Payment(failedOrder.ToString("N") + "failed", failedOrder, "expired", "unpaid"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Request(client, HttpMethod.Get,
                $"/api/commerce/downloads/{slug}", other.Cookie)).StatusCode);
            var history = await (await Request(client, HttpMethod.Get, "/api/commerce/purchases", buyer.Cookie))
                .Content.ReadFromJsonAsync<PurchaseHistoryItem[]>();
            Assert.Equal("sandbox-completed", Assert.Single(history!).PaymentStatus);

            using var adminFactory = factory.WithWebHostBuilder(host =>
                host.UseSetting(Prefix + "AdministratorUserIds:0", buyer.UserId.ToString("D")));
            using var admin = adminFactory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            var path = $"/api/commerce/sandbox/admin/orders/{orderId}/refund";
            Assert.Equal(HttpStatusCode.Forbidden, (await Request(admin, HttpMethod.Post, path, other.Cookie)).StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, (await Request(admin, HttpMethod.Post, path, buyer.Cookie)).StatusCode);
            var refund = new { id = $"evt_{suffix}refund", livemode = false, type = "refund.updated",
                data = new { @object = new { @object = "refund", id = "re_fixture", payment_intent = $"pi_{suffix}",
                    status = "succeeded", amount = 1299, currency = "usd" } } };
            Assert.Equal(HttpStatusCode.NoContent, (await Event(admin, refund)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await Event(admin, refund)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Request(client, HttpMethod.Get,
                $"/api/commerce/downloads/{slug}", buyer.Cookie)).StatusCode);
            await using var verify = factory.Services.CreateAsyncScope();
            var context = verify.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var ledger = await context.SandboxFeeEntries.Where(x => x.PurchaseId == orderId).ToListAsync();
            Assert.Equal(new[] { -65, -13, 13, 65 }, ledger.Select(x => x.AmountMinorUnits).Order().ToArray());
            Assert.Equal(3, await context.SandboxWebhookReceipts.CountAsync(x => x.PurchaseId == orderId));
            Assert.Equal("sandbox-failed", (await context.CommercePurchases.FindAsync(failedOrder))!.PaymentStatus);
            Assert.False(await context.SandboxFeeEntries.AnyAsync(x => x.PurchaseId == failedOrder));
            Assert.Equal("sandbox-refunded", (await context.CommercePurchases.FindAsync(orderId))!.PaymentStatus);
        }
        finally { folder.Delete(recursive: true); }
    }

    private static async Task<(Guid UserId, string Cookie)> Register(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/identity/register", new {
            email = $"{Guid.NewGuid():N}@example.test", password = "Local-Sandbox7!", displayName = "Test Buyer",
            tenantName = $"Sandbox {Guid.NewGuid():N}" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var session = (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
        return (session.User.UserId, response.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
    }

    private static async Task<HttpResponseMessage> Request(HttpClient client, HttpMethod method, string path, string? cookie = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        request.Headers.Add("X-Marketplace-Action", "sandbox");
        return await client.SendAsync(request);
    }

    private static object Payment(string suffix, Guid order, string type, string status) =>
        new { id = $"evt_{suffix}", livemode = false, type = $"checkout.session.{type}", data = new { @object = new
        {
            @object = "checkout.session", id = $"cs_test_{order:N}", client_reference_id = order.ToString("D"),
            payment_intent = $"pi_{order:N}", payment_status = status, amount_total = 1299, currency = "usd",
        } } };

    private static async Task<HttpResponseMessage> Event(HttpClient client, object value, bool tampered = false)
    {
        var body = JsonSerializer.Serialize(value);
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/commerce/sandbox/stripe-events");
        var digest = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(HookSecret),
            Encoding.UTF8.GetBytes($"{timestamp}.{body}")));
        message.Headers.Add("Stripe-Signature", $"t={timestamp},v1={digest}");
        message.Content = new StringContent(tampered ? body + " " : body, Encoding.UTF8, "application/json");
        return await client.SendAsync(message);
    }

    private sealed class StripeFixture : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("api.stripe.com", request.RequestUri!.Host);
            Assert.NotEmpty(request.Headers.GetValues("Idempotency-Key"));
            Assert.Equal("sk_test_fixture", request.Headers.Authorization!.Parameter);
            if (request.RequestUri.AbsolutePath.EndsWith("/refunds", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"id":"re_fixture"}""") };
            var form = await request.Content!.ReadAsStringAsync(cancellationToken);
            var order = Guid.Parse(form.Split('&').Single(x => x.StartsWith("client_reference_id=")).Split('=')[1]);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id = $"cs_test_{order:N}", url = $"https://checkout.stripe.com/c/pay/cs_test_{order:N}" })
            };
        }
    }
}
