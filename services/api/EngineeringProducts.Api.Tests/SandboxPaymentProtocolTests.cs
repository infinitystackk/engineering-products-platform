using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EngineeringProducts.Api.Commerce.Application;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class SandboxPaymentProtocolTests
{
    private const string Secret = "whsec_protocol_test_secret";

    [Theory]
    [InlineData(1299, 100, 13)]
    [InlineData(1299, 500, 65)]
    [InlineData(50, 100, 1)]
    [InlineData(150, 100, 2)]
    [InlineData(1_000_000, 100, 10_000)]
    public void Fee_uses_integer_minor_units_and_half_up_rounding(int amount, int basisPoints, int expected) =>
        Assert.Equal(expected, SandboxOrderProcessor.Fee(amount, basisPoints));

    [Theory]
    [InlineData(-1, 100)]
    [InlineData(10, -1)]
    [InlineData(10, 10_001)]
    public void Fee_rejects_invalid_amounts_and_rates(int amount, int basisPoints) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SandboxOrderProcessor.Fee(amount, basisPoints));

    [Fact]
    public void VerifyEvent_rejects_live_mode_events_even_with_a_valid_signature()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var payment = Create(now);
        var body = Encoding.UTF8.GetBytes("""
            {"id":"evt_live_1","livemode":true,"type":"checkout.session.completed","data":{"object":{"object":"checkout.session","id":"cs_test_1","client_reference_id":"9a3bc861-c5ad-4ce8-8c07-6cf65e5d2f3c","amount_total":1299,"currency":"usd","payment_status":"paid","payment_intent":"pi_test_1"}}}
            """);

        Assert.Null(payment.VerifyEvent(body, Signature(body, now)));
    }

    [Theory]
    [InlineData(-301)]
    [InlineData(301)]
    public void VerifyEvent_rejects_signatures_outside_the_five_minute_window(int offsetSeconds)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var payment = Create(now);
        var body = Encoding.UTF8.GetBytes("{}");

        Assert.Null(payment.VerifyEvent(body, Signature(body, now.AddSeconds(offsetSeconds))));
    }

    private static StripeSandboxPayments Create(DateTimeOffset now)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Commerce:StripeSandbox:WebhookSecret"] = Secret,
        }).Build();
        return new StripeSandboxPayments(new HttpClient(), configuration, new FixedTimeProvider(now));
    }

    private static string Signature(byte[] body, DateTimeOffset timestamp)
    {
        var seconds = timestamp.ToUnixTimeSeconds();
        var payload = Encoding.ASCII.GetBytes(seconds.ToString(CultureInfo.InvariantCulture) + ".")
            .Concat(body).ToArray();
        var digest = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), payload)).ToLowerInvariant();
        return $"t={seconds},v1={digest}";
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
