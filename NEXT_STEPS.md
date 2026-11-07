# Next Steps — Exact Continuation Plan

Last updated: 2026-11-07. Current repository integration target is `develop` at `874d2e551d635a83cc7a9c84a5631e6055998b42`. Historical local-checkout notes and older demo reports below are retained as evidence, not as current runtime claims. See `IMPLEMENTATION_STATUS.md` and `docs/IMPLEMENTATION_LEDGER.md` for verified status.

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

## Integration update — 2026-11-07

PR #15 local development environment hardening and PR #16 shared-platform foundation are both merged into develop. PR #16 CI run 42363351241 passed: PostgreSQL migrations applied, 73 API tests passed, worker build passed, API image startup/smoke passed, and integrated Compose demo/storefront/catalogue/workspace smoke passed.

The shared-platform implementation candidate includes the initial Prompts 02–08 slices. Its documented limitations remain: no production OIDC account provisioning, no distributed durable job broker, no live provider adapters, no configurable policy-as-code, no external email/webhook delivery, and no production object storage. Do not mark the phase complete until the exact reconciled PR head passes API, PostgreSQL migration, worker and integrated demo checks.


## Prompt 09 execution update — 2026-11-07

- User Portal implementation is on draft PR #18: https://github.com/Ravi-kumar532/engineering-products-platform/pull/18
- Branch: `feat/user-portal-foundation`; exact verified head: `384fd1411192cfb0beaefdb44539626af886c4ec`.
- Frontend validation [42365165804](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165804) passed typecheck, production build and 8 Playwright tests.
- API/Compose validation [42365165817](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165817) passed all 75 API tests, clean PostgreSQL migrations, API container smoke, integrated Compose demo smoke and worker validation.
- User Portal now has account registration/login/logout (Development/Testing only), profile update, persisted vendor onboarding request/status, workspace context, same-origin allowlisted BFF routes, responsive account states and light/dark theme. Vendor request does not grant vendor role.
- `apps/web` has its own Dockerfile and Compose `web` service; it is the User Portal deployment boundary. Admin Portal remains a separate Prompt 10 application.
- PR #18 is still draft and not merged. Do not start Prompt 10 until PR #18 is reviewed and integrated.
- Production OIDC, email verification/recovery, session revocation/refresh and full multi-organization RBAC remain Prompt 17 work.


## GitHub Actions initialization re-audit — 2026-11-08

The live audit confirms main `cc6b16e50e390fdc14e7941bbb9a9352df7d8ccd` and develop `28c74fa1c5b9c927b08e07d13acda7521d7bc309`; main contains two commits not yet in develop, limited by the compare result to the two Kubernetes test files. The affected PRs #22, #24, #25 and #26 remain open drafts.

Diagnostic PR #27 adds a minimal runner smoke workflow with `contents: read`, `ubuntu-latest`, checkout and shell assertions. Run 42411922653 and its retry both failed before recording any steps; job logs return HTTP 404 `BlobNotFound`. Run 42411922662 on the same PR also has no steps/logs. The failure therefore reproduces outside application-specific workflows. It is not yet possible to prove whether the runner was unassigned, initialization failed, or logs were not retained.

Earlier API run 42365565269 and frontend run 42365565259 expose normal steps and readable logs. No workflow change is justified by current evidence. The GitHub connector does not expose account billing, repository/organization Actions settings, runner groups, environment protection or hosted-runner service telemetry. Keep all feature PRs unmerged; request administrator investigation and GitHub Support telemetry if necessary.
