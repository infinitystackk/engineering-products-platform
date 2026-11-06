# Next Steps — Exact Continuation Plan

Audit baseline: remote develop `423d2bd57577d485c8ab31b2d57eb04ce0545fa0`; current develop is `09c66d414d0430f142f53d7e19083f7c1b788d87`, which merged stabilization PR #9. Last checked 2026-11-06 UTC. See `PROJECT_HANDOVER.md` and `BRANCH_INTEGRATION_REPORT.md`.

## Active milestone

**Frontend-first integrated demo — source-head CI gates pass and PR #9 is merged.** The API allowlist fix corrected the internal `api` hostname rejection. Current frontend/Playwright run `42244059484` and integrated API/PostgreSQL/Compose/worker run `42244059418` passed. A local integrated Compose run remains unverified because Docker is not installed on this host.

## Next task: run the integrated stack on a Docker host when available

1. On a Docker-capable machine, follow `DEMO_GUIDE.md` to run `make setup`, set a unique local-only PostgreSQL password, validate Compose and start the integrated stack.
2. Confirm the seeded homepage and health endpoints, inspect all nine workspace routes and responsive views, and review browser console output.
3. Do not merge stale PR #4/#5 branches wholesale: their catalogue/Product Factory foundations already exist in develop, and their current trees would remove newer work.
4. Keep PR #6 (`develop` → `main`) open until the owner explicitly authorizes release integration and the branch divergence is reviewed.
5. Do not imply customer accounts, checkout, orders, payments or secure downloads exist.

## Subsequent work only after demo gate is green

1. Preserve PR #4/#5 branches for review: their feature foundations are already present in develop through `8e23c0b`, and the current PR trees are stale/non-mergeable. Do not retarget or merge them blindly. PR #8 remains merged into the ingestion feature branch.
2. Implement OIDC token validation, scoped RBAC, tenant isolation, audit events and negative authorization tests.
3. Marketplace customer accounts, orders, sandbox payment provider/webhooks, entitlements and secure downloads.
4. Product Factory publishing workflow: isolated builds, quarantine, approvals, SBOM/provenance and artifact storage.
5. Real product-specific APIs/adapters, then approved multi-cloud deployment integrations.

## Branch and safety rules

- Preserve `main` and `develop`; do not delete open-PR branches.
- No force push, reset, clean or branch deletion without first inspecting and preserving local work.
- GitHub audit showed branches not protected; configure branch protection/rulesets with owner/admin access, do not assume protection exists.
- No production deployment, paid cloud apply or live payment activation without explicit approval.

## Current verification — 2026-11-06

PR #9 is merged into `develop` at `09c66d414d0430f142f53d7e19083f7c1b788d87` (source head `22bb405387e16d1d6fc1694334dd0fc82e80a34b`). The actual CI failure was host filtering: API `AllowedHosts` lacked the Compose DNS name `api`. It now allows that service host. Frontend/Playwright run [42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484), integrated API/PostgreSQL/Compose/worker run [42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418), and duplicate run [42244051266](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244051266) all passed. CI verified HTTP 200 from the web container, seeded-product SSR and all nine workspace routes.

Local frontend typecheck/build and npm audit passed (0 advisories after the PostCSS 8.5.23 override). Browser inspection covered console, product index, IaC action and all nine routes. Local Docker is unavailable, so the local storefront has no API and displays its explicit disconnected state; .NET 10 is unavailable and local Playwright Chromium could not be installed. CI is the integrated-stack evidence. Catalogue/worker foundations are already on `develop` via `8e23c0b`; PR #4/#5 remain stale/open/non-mergeable and their current trees are not safe to merge. PR #6 remains open; do not merge `develop` to `main`.
