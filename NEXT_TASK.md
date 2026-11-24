# Next Task

Active mission: build the complete Engineering Products Platform per the master prompt and [implementation checklist](docs/MASTER_IMPLEMENTATION_CHECKLIST.md). Maintain working local behavior across milestones; a sample UI or roadmap is not a completed product.

## Completed milestone: identity foundation

The branch now has tenant and user persistence, password hashing, short-lived signed HTTP-only sessions, tenant-admin authorization, security audit events, rate-limited Development-only password registration/login, and a same-origin account page. API and frontend tests exercise registration, login, cookie auth, role-protected tenant access, weak-password rejection and production route gating. Production requires a configured signing key and does not enable local password endpoints. OIDC/SSO, account recovery, email verification, MFA, invitations, revocation and tenant switching remain open.

## Completed milestone: tenant workspace API

The API supports persisted project list/detail/create/update/archive and environment list/create/update/archive. Tenant scope comes only from the signed session, and cross-tenant reads and writes return 404. The PostgreSQL migration and 74 API tests passed in hosted CI run [42289581701](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42289581701).

## Current `main` update — 2026-11-25

The account page, tenant-scoped workspace API/UI, IaC network package generator, catalogue search/details, pricing, currency and integrity display are now integrated on `main`. API tests cover session behavior, workspace isolation and the published-only catalogue. A local PostgreSQL 16 test database has been migrated and the EF model snapshot is consistent.

The public `/about` experience presents the approved platform history, supplied impact figures, and ecosystem vision; it links to the real catalogue. Existing product versions are immutable in the deterministic package builder, and demo seeding cannot silently replace a published artifact.

## Remaining work

1. Run the browser E2E suite on a host where Playwright Chromium installs and launches. The local headless-shell installer stalled before creating the executable.
2. Validate upgrades from the exact pre-integration `main` database schema, in addition to the verified fresh migration path.
3. Implement private artifact storage, upload inspection, quarantine, independent approval and immutable publication before enabling customer access.
4. Implement production OIDC/SSO and the full membership/scoped-role model; local password registration is Development-only.
5. Implement paid-commerce boundaries only with a verified provider sandbox/webhook, then entitlements and short-lived authorized downloads. No fake payment success.
6. Add the functional or explicitly disconnected workflows, APIs, persistence, and tests for remaining engineering modules.
7. Complete security, Compose, deployment, backup/rollback, and production operations review. No deployment is authorized in this task.

Read `PROJECT_HANDOVER.md`, `PROJECT_STATUS.md`, `NEXT_STEPS.md`, `DEMO_GUIDE.md`, `TECHNICAL_DECISIONS.md`, `AGENTS.md` and `DECISIONS.md` first.

## Safety

Preserve current work and branches, including IaC PR #10. No force-push, reset, clean, or branch deletion. No hardcoded credentials, live payment activation, paid infrastructure, cloud apply or production deployment without explicit owner approval. External adapters must show disconnected status when unconfigured. Prefer localhost Compose for final presentation while no hosting target is configured.
