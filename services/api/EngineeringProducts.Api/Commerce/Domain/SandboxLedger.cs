namespace EngineeringProducts.Api.Commerce.Domain;

public sealed record SandboxWebhookReceipt(string EventId, Guid PurchaseId, DateTimeOffset ReceivedAtUtc);

public sealed record SandboxFeeEntry(Guid PurchaseId, string Kind, int AmountMinorUnits, string Currency,
    DateTimeOffset CreatedAtUtc);
