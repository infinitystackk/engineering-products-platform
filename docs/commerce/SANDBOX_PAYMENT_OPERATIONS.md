# Sandbox Payment Operations

## Scope and safety

The current integration is Stripe Checkout **test mode only**. It accepts only Stripe test API keys (`sk_test_…` or restricted `rk_test_…`), rejects webhook events whose `livemode` value is not `false`, and exposes routes only when the host is `Development` or `MarketplaceSandbox` and `Commerce:StripeSandbox:Enabled=true`. The checkout, order, entitlement, refund, and fee records are explicitly sandbox records. This is not production payment processing and must not be described as collecting money.

Do not enable this feature in `Production`. Live credentials, live webhooks, and live payment activation require separate owner approval. Never place credentials in source control, a `.env` committed to Git, test output, or chat.

## Configuration

Provide these values through the local secret manager or an environment-specific secret store:

| Setting | Value |
| --- | --- |
| `Commerce__StripeSandbox__Enabled` | `true` only for a permitted sandbox host. |
| `Commerce__StripeSandbox__SecretKey` | Stripe test secret/restricted key beginning `sk_test_` or `rk_test_`. |
| `Commerce__StripeSandbox__WebhookSecret` | Test endpoint signing secret beginning `whsec_`. |
| `Commerce__StripeSandbox__StorefrontOrigin` | Bare HTTPS storefront origin, without a path. |
| `Commerce__StripeSandbox__AdministratorUserIds__0` | Optional approved test administrator user UUID for sandbox order/refund administration. |
| `Commerce__Fees__ListingBasisPoints` | `100` for 1%. |
| `Commerce__Fees__PlatformBasisPoints` | `500` for 5%. |

Fee rates are stored with each sandbox order as integer minor units using half-up rounding. Changing configuration after checkout does not rewrite the quoted order fees. The sandbox fee ledger is not a settlement ledger.

## Stripe test endpoint

Create a webhook endpoint in Stripe **test mode** targeting:

```text
POST https://<sandbox-api-host>/api/commerce/sandbox/stripe-events
```

Subscribe it to:

- `checkout.session.completed`
- `checkout.session.expired`
- `checkout.session.async_payment_succeeded`
- `checkout.session.async_payment_failed`
- `refund.created`
- `refund.updated`
- `refund.failed`

Copy that endpoint's test signing secret into the secret store. The endpoint validates the exact request-body signature, a five-minute timestamp window, provider object IDs, event shape, amount/currency, and `livemode=false`. Stripe retries are recorded by event ID and processed transactionally; they must not create duplicate entitlements or fee entries. Checkout uses a stable order idempotency key and card-only test checkout. A full refund uses a stable order refund idempotency key and revokes the associated entitlement only after a verified successful refund event.

## Acceptance procedure

1. Use an isolated sandbox database and a harmless package whose SHA-256 is recorded.
2. Configure only test-mode keys and the HTTPS sandbox storefront origin.
3. Create a test buyer, start checkout, and complete Stripe's documented test-card flow.
4. Confirm the order remains pending until a verified signed webhook arrives.
5. Confirm purchase history reports a sandbox status, the entitlement is tied to the exact release, and the authorized downloaded ZIP matches its published SHA-256.
6. Replay the same webhook and verify the receipt count, entitlement, and fee ledger do not duplicate.
7. Send a failed checkout event and verify it creates no entitlement.
8. Exercise a test refund; confirm the successful signed refund revokes access once and adds equal-and-opposite fee ledger entries.
9. Verify an altered signature, stale signature, live-mode event, malformed object, amount/currency mismatch, and unauthorized refund administrator are rejected.

## Separate production activation checklist

Before considering live payments, the owner must select and onboard the provider account, complete required legal/KYC setup, configure production-only restricted credentials and production webhook endpoint, validate pricing/tax/refund/chargeback treatment, review provider terms and fees, and explicitly approve activation. No production payment credentials or activation steps are implemented by this sandbox runbook.
