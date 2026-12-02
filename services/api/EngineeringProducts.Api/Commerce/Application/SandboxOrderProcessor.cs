using EngineeringProducts.Api.Commerce.Domain;
using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Commerce.Application;

public sealed class SandboxOrderProcessor(PlatformDbContext db, TimeProvider clock)
{
    public async Task<bool> ProcessVerifiedEventAsync(SandboxPaymentEvent message, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        // Serialize all events for this order, including duplicates across worker processes.
        var locked = message.OrderId is { } orderId
            ? db.CommercePurchases.FromSqlInterpolated(
                $"SELECT * FROM commerce.purchases WHERE \"Id\" = {orderId} FOR UPDATE")
            : db.CommercePurchases.FromSqlInterpolated(
                $"SELECT * FROM commerce.purchases WHERE \"SandboxPaymentIntentId\" = {message.PaymentIntentId} FOR UPDATE");
        var order = await locked.SingleOrDefaultAsync(token);
        if (order is null || order.PriceMinorUnits != message.AmountMinorUnits || order.Currency != message.Currency)
            return false;
        if (await db.SandboxWebhookReceipts.AnyAsync(x => x.EventId == message.EventId && x.PurchaseId == order.Id, token))
            return true;
        var now = clock.GetUtcNow();
        switch (message.State)
        {
            case "payment-confirmed" or "payment-failed":
                if (order.SandboxCheckoutId is null || order.SandboxCheckoutId != message.SessionId) return false;
                if (order.PaymentStatus != "sandbox-pending") break;
                if (message.State == "payment-failed")
                {
                    order.PaymentStatus = "sandbox-failed";
                    break;
                }
                if (message.PaymentIntentId is null) return false;
                order.PaymentStatus = "sandbox-completed";
                order.SandboxPaymentIntentId = message.PaymentIntentId;
                var entitlement = await FindEntitlement(order, token);
                if (entitlement is null)
                {
                    db.CommerceEntitlements.Add(new CommerceEntitlement
                    {
                        Id = Guid.NewGuid(), UserId = order.UserId, TenantId = order.TenantId,
                        PurchaseId = order.Id, ProductReleaseId = order.ProductReleaseId, GrantedAtUtc = now,
                    });
                }
                else if (entitlement.RevokedAtUtc is not null)
                {
                    entitlement.PurchaseId = order.Id;
                    entitlement.GrantedAtUtc = now;
                    entitlement.RevokedAtUtc = null;
                    entitlement.ExpiresAtUtc = null;
                }
                else return false;

                var listing = order.SandboxListingFeeMinorUnits
                    ?? throw new InvalidOperationException("The order is missing its listing fee quote.");
                var platform = order.SandboxPlatformFeeMinorUnits
                    ?? throw new InvalidOperationException("The order is missing its platform fee quote.");
                db.SandboxFeeEntries.AddRange(
                    new SandboxFeeEntry(order.Id, "listing-fee", listing, order.Currency, now),
                    new SandboxFeeEntry(order.Id, "platform-fee", platform, order.Currency, now));
                break;

            case "refund-failed":
                if (message.RefundId is null || order.SandboxRefundId != message.RefundId)
                    return false;
                if (order.PaymentStatus == "sandbox-refund-pending")
                    order.PaymentStatus = "sandbox-completed";
                break;

            case "refund-confirmed":
                if (order.PaymentStatus == "sandbox-refunded")
                {
                    if (order.SandboxRefundId != message.RefundId) return false;
                    break;
                }
                if (message.RefundId is null || order.SandboxRefundId != message.RefundId ||
                    order.PaymentStatus != "sandbox-refund-pending")
                    return false;
                order.PaymentStatus = "sandbox-refunded";
                var granted = await FindEntitlement(order, token);
                if (granted is null || granted.PurchaseId != order.Id) return false;
                granted.RevokedAtUtc = now;
                var fees = await db.SandboxFeeEntries.Where(x => x.PurchaseId == order.Id).ToListAsync(token);
                if (fees.Count != 2) return false;
                foreach (var fee in fees)
                    db.SandboxFeeEntries.Add(fee with
                    {
                        Kind = fee.Kind + "-reversal", AmountMinorUnits = -fee.AmountMinorUnits, CreatedAtUtc = now,
                    });
                break;
            default:
                return false;
        }

        db.SandboxWebhookReceipts.Add(new SandboxWebhookReceipt(message.EventId, order.Id, now));
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }

    private Task<CommerceEntitlement?> FindEntitlement(CommercePurchase order, CancellationToken token) =>
        db.CommerceEntitlements.SingleOrDefaultAsync(x => x.TenantId == order.TenantId &&
            x.UserId == order.UserId && x.ProductReleaseId == order.ProductReleaseId, token);

    // One rounding rule for all currencies: round half up on nonnegative minor units.
    public static int Fee(int minorUnits, int basisPoints)
    {
        if (minorUnits < 0 || basisPoints is < 0 or > 10_000)
            throw new ArgumentOutOfRangeException(nameof(basisPoints), "Invalid sale amount or fee rate.");
        return checked((int)(((long)minorUnits * basisPoints + 5_000) / 10_000));
    }
}
