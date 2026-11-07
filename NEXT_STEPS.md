# Next Steps — Exact Continuation Plan

Last updated: 2026-11-07. The current working tree is on `main`; see `IMPLEMENTATION_STATUS.md` for exact local changes and verification. The historical 2026-11-06 demo report below remains as evidence, not as current environment status.

## Active milestone

**Authenticated Product Factory publishing slice implemented and running locally.** Vendors can create owned drafts and upload bounded ZIP versions into private quarantine; validation is non-executing; a separate publisher role can promote verified versions to the catalogue. The additive migration is applied to the local development database and the API/storefront smoke checks pass.

## Next task: marketplace purchase and entitlement foundation

1. Configure the actual OIDC issuer/audience and provision `vendor` / `product-publisher` roles; add integration tests against the selected identity provider.
2. Implement customer accounts, orders and purchase state without activating live payments.
3. Add entitlements bound to successful orders and immutable product-version digests.
4. Add authorized, audited downloads with short-lived/revocable links; replace the local filesystem adapter with private object storage and add quarantine retention/scanning.
5. Add sandbox payment provider/webhooks and deployment orchestration only after the authorization and audit controls are tested.

## Subsequent work only after demo gate is green

1. Complete runtime identity configuration and broader scoped RBAC/tenant isolation.
2. Deliver purchases → entitlements → secure downloads → sandbox payments, with audit and idempotent order/webhook handling.
3. Add malware/secret/license scans, SBOM/provenance, approval records and production-grade private object storage.
4. Implement controlled deployment orchestration after policy, isolation and rollback controls are in place.
5. Continue real product-specific APIs/adapters and only then approved multi-cloud execution.

## Branch and safety rules

- Preserve `main` and `develop`; do not delete open-PR branches.
- No force push, reset, clean or branch deletion without first inspecting and preserving local work.
- GitHub audit showed branches not protected; configure branch protection/rulesets with owner/admin access, do not assume protection exists.
- No production deployment, paid cloud apply or live payment activation without explicit approval.

## Current verification — 2026-11-06

PR #9 is merged into `develop` with merge commit `09c66d414d0430f142f53d7e19083f7c1b788d87` (source head `22bb405387e16d1d6fc1694334dd0fc82e80a34b`). The actual CI failure was host filtering: API `AllowedHosts` lacked the Compose DNS name `api`. It now allows that service host. Frontend/Playwright run [42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484), integrated API/PostgreSQL/Compose/worker run [42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418), and duplicate run [42244051266](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244051266) all passed. CI verified HTTP 200 from the web container, seeded-product SSR and all nine workspace routes.

Local frontend typecheck/build and npm audit passed (0 advisories after the PostCSS 8.5.23 override). Browser inspection covered console, product index, IaC action and all nine routes. Local Docker is unavailable, so the local storefront has no API and displays its explicit disconnected state; .NET 10 and local Playwright Chromium are unavailable. PR #4/#5 are closed as superseded with branches preserved. PR #6 is ready for review after API/PostgreSQL, worker, Compose, Terraform, PowerShell, frontend typecheck/build, and Playwright passed on the release candidate. Reviewer approval remains before merge.

## Current Product Factory verification — 2026-11-07

- API integration suite: 63 passed, 0 failed. Both Compose variants validate.
- The additive publishing migration was applied to the local PostgreSQL database; the existing sample product remained in the catalogue.
- Rebuilt API is healthy; anonymous product draft creation returns HTTP 401; storefront returns HTTP 200.
- No production OIDC provider is configured in this workspace. The local filesystem artifact adapter is development-only; downloads, malware scanning, customer orders, entitlements, sandbox payments, and deployment orchestration remain future work.

## Shared-platform foundation continuation — 2026-11-07

The feature branch feat/shared-platform-foundation now contains candidate implementation slices for identity/tenant workspaces, integrations and encrypted secrets, workflows/jobs, approvals/policy/notifications, and a tenant-scoped private artifact registry. See IMPLEMENTATION_STATUS.md and services/api/README.md for the exact behavior and explicit limitations.

This is not yet integrated into develop. The next gate is hosted CI for its API compilation, additive migrations, API tests, worker startup and integrated Compose demo. Reconcile against the latest develop after the separate PR #15 local environment fix is resolved. Do not merge to main.

The following are deliberately not claimed as complete: production OIDC account lifecycle, multi-organization memberships, distributed durable job broker/leases, provider-specific integration validation, configurable policy-as-code, email/webhook delivery, secret rotation/cloud secret-manager adapters, production object storage, signed downloads, marketplace commerce or production deployment.
