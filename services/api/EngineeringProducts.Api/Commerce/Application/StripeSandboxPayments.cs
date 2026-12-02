using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EngineeringProducts.Api.Commerce.Application;

public sealed record SandboxCheckout(string SessionId, Uri Url);
public sealed record SandboxPaymentEvent(string EventId, string Type, string State, Guid? OrderId,
    string? SessionId, string? PaymentIntentId, string? RefundId, int AmountMinorUnits, string Currency);

/// <summary>Stripe-hosted Checkout and full refunds using sandbox credentials only.</summary>
public sealed class StripeSandboxPayments(HttpClient client, IConfiguration configuration, TimeProvider clock)
{
    private const string Prefix = "Commerce:StripeSandbox:";

    public async Task<SandboxCheckout> CreateCheckoutAsync(Guid orderId, int amount, string currency,
        string productName, CancellationToken token)
    {
        ValidateAmount(amount, currency);
        var storefront = Storefront(configuration);
        var id = orderId.ToString("D");
        using var json = await PostAsync("checkout/sessions", $"checkout-{id}", new Dictionary<string, string>
        {
            ["mode"] = "payment",
            ["client_reference_id"] = id,
            ["payment_intent_data[metadata][order_id]"] = id,
            ["success_url"] = new Uri(storefront, "/account").AbsoluteUri,
            ["cancel_url"] = new Uri(storefront, "/catalogue").AbsoluteUri,
            ["payment_method_types[0]"] = "card",
            ["line_items[0][quantity]"] = "1",
            ["line_items[0][price_data][currency]"] = currency.ToLowerInvariant(),
            ["line_items[0][price_data][unit_amount]"] = amount.ToString(CultureInfo.InvariantCulture),
            ["line_items[0][price_data][product_data][name]"] = productName,
        }, token);
        var response = json.RootElement;
        var session = Text(response, "id");
        if (!ProviderId(session, "cs_test_") || !Uri.TryCreate(Text(response, "url"), UriKind.Absolute, out var url) ||
            url.Scheme != "https" || url.Host != "checkout.stripe.com" || !url.IsDefaultPort || url.UserInfo.Length != 0)
            throw new InvalidOperationException("Stripe returned an unexpected checkout session.");
        return new SandboxCheckout(session!, url);
    }

    public async Task<string> RequestFullRefundAsync(Guid orderId, string paymentIntent, int amount, string currency,
        CancellationToken token)
    {
        ValidateAmount(amount, currency);
        if (!ProviderId(paymentIntent, "pi_")) throw new ArgumentException("Invalid payment intent.");
        using var json = await PostAsync("refunds", $"refund-{orderId:D}", new Dictionary<string, string>
        {
            ["payment_intent"] = paymentIntent,
            ["amount"] = amount.ToString(CultureInfo.InvariantCulture),
            ["metadata[order_id]"] = orderId.ToString("D"),
        }, token);
        var refund = Text(json.RootElement, "id");
        return ProviderId(refund, "re_") ? refund! : throw new InvalidOperationException("Unexpected refund response.");
    }

    public SandboxPaymentEvent? VerifyEvent(byte[] body, string signature)
    {
        var secret = configuration[Prefix + "WebhookSecret"];
        if (secret is null || !secret.StartsWith("whsec_", StringComparison.Ordinal) ||
            body.Length is 0 or > 65_536 || signature.Length > 4096)
            return null;
        var fields = signature.Split(',');
        var timestamps = fields.Where(field => field.StartsWith("t=", StringComparison.Ordinal)).ToArray();
        if (timestamps.Length != 1 ||
            !long.TryParse(timestamps[0].AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp))
            return null;
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (timestamp < now - 300 || timestamp > now + 300) return null;
        var prefix = Encoding.ASCII.GetBytes($"{timestamp.ToString(CultureInfo.InvariantCulture)}.");
        var payload = new byte[prefix.Length + body.Length];
        prefix.CopyTo(payload, 0);
        body.CopyTo(payload, prefix.Length);
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), payload);
        var verified = false;
        foreach (var field in fields.Where(field => field.StartsWith("v1=", StringComparison.Ordinal) && field.Length == 67))
        {
            try { verified |= CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(field.AsSpan(3))); }
            catch (FormatException) { }
        }
        if (!verified) return null;

        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            if (root.GetProperty("livemode").ValueKind != JsonValueKind.False) return null;
            var id = Text(root, "id");
            var type = Text(root, "type");
            if (!ProviderId(id, "evt_") || type is null) return null;
            var item = root.GetProperty("data").GetProperty("object");
            var currency = Text(item, "currency")?.ToUpperInvariant();
            if (currency is null || !Regex.IsMatch(currency, @"\A[A-Z]{3}\z")) return null;

            if (type is "refund.created" or "refund.updated" or "refund.failed")
            {
                var refund = Text(item, "id");
                var payment = Text(item, "payment_intent");
                var refundState = Text(item, "status") switch
                {
                    "succeeded" => "refund-confirmed",
                    "failed" or "canceled" => "refund-failed",
                    _ => null
                };
                if (Text(item, "object") != "refund" || refundState is null ||
                    !ProviderId(refund, "re_") || !ProviderId(payment, "pi_") ||
                    !item.GetProperty("amount").TryGetInt32(out var amount) || amount <= 0)
                    return null;
                return new SandboxPaymentEvent(id!, type, refundState, null, null, payment, refund, amount, currency);
            }

            var session = Text(item, "id");
            var intent = Text(item, "payment_intent");
            if (Text(item, "object") != "checkout.session" || !ProviderId(session, "cs_test_") ||
                !Guid.TryParseExact(Text(item, "client_reference_id"), "D", out var order) ||
                !item.GetProperty("amount_total").TryGetInt32(out var total) || total <= 0)
                return null;
            var state = type switch
            {
                "checkout.session.completed" or "checkout.session.async_payment_succeeded"
                    when Text(item, "payment_status") == "paid" && ProviderId(intent, "pi_") => "payment-confirmed",
                "checkout.session.expired" or "checkout.session.async_payment_failed"
                    when Text(item, "payment_status") == "unpaid" => "payment-failed",
                _ => null
            };
            return state is null ? null : new SandboxPaymentEvent(id!, type, state, order, session, intent, null, total, currency);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    private async Task<JsonDocument> PostAsync(string path, string idempotencyKey,
        Dictionary<string, string> fields, CancellationToken token)
    {
        var key = ApiKey(configuration);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.stripe.com/v1/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        request.Content = new FormUrlEncodedContent(fields);
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(token), cancellationToken: token);
    }

    public static void ValidateConfiguration(IConfiguration configuration)
    {
        _ = ApiKey(configuration);
        _ = Storefront(configuration);
        if (configuration[Prefix + "WebhookSecret"] is not { } secret ||
            !secret.StartsWith("whsec_", StringComparison.Ordinal) || secret.Length <= 6)
            throw new InvalidOperationException("A Stripe sandbox webhook signing secret is required.");
    }

    private static string ApiKey(IConfiguration configuration)
    {
        var key = configuration[Prefix + "SecretKey"];
        if (key is null || !Regex.IsMatch(key, @"\A(?:sk|rk)_test_[A-Za-z0-9]+\z"))
            throw new InvalidOperationException("Only a Stripe sandbox API key is accepted.");
        return key;
    }

    private static Uri Storefront(IConfiguration configuration)
    {
        if (!Uri.TryCreate(configuration[Prefix + "StorefrontOrigin"], UriKind.Absolute, out var storefront) ||
            storefront.Scheme != "https" || storefront.UserInfo.Length != 0 ||
            storefront.PathAndQuery != "/" || storefront.Fragment.Length != 0)
            throw new InvalidOperationException("A bare HTTPS storefront origin is required.");
        return storefront;
    }

    private static void ValidateAmount(int amount, string currency)
    {
        if (amount is <= 0 or > 1_000_000 || !Regex.IsMatch(currency, @"\A[A-Z]{3}\z"))
            throw new ArgumentException("Invalid checkout amount or currency.");
    }

    private static bool ProviderId(string? value, string prefix) => value is not null &&
        value.Length <= 128 && value.StartsWith(prefix, StringComparison.Ordinal) &&
        value.Length > prefix.Length && value.AsSpan(prefix.Length).ToString().All(char.IsAsciiLetterOrDigit);

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
