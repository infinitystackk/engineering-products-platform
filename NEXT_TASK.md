# Next Task

## Current repository state — 2026-11-07

- Repository: `Ravi-kumar532/engineering-products-platform`
- Integration branch: `develop`
- Current develop commit: `874d2e551d635a83cc7a9c84a5631e6055998b42`
- Stable branch: `main`; do not merge to main or deploy production without explicit owner approval.
- PR #11 Product Factory publishing is merged.
- PR #13 Compose host-port collision fix is merged; PR-head and post-merge CI passed.
- PR #15 local environment hardening is merged.
- PR #16 shared identity, tenant/workspace, secrets, integrations, jobs, approvals, notifications and artifact-registry foundations is merged.
- PR #10 is closed without merge. Preserve its branch; the IaC network package generator remains unintegrated. Identity/workspace work was reused selectively through PR #16.
- PR #12 original audit ledger remains open/draft and preserved.
- PR #17 documentation/status update remains open and preserved.
- PR #18 User Portal Foundation is open/draft, base `develop`, branch `feat/user-portal-foundation`, exact head `384fd1411192cfb0beaefdb44539626af886c4ec`.

## Latest milestone — Prompt 09

Prompt 09 implementation is on PR #18 and is not yet integrated into develop.

Implemented:
- Public storefront account entry and User Portal account page.
- Registration/login/logout using existing Development/Testing identity endpoints and HTTP-only session cookie.
- Profile update persisted through the API with tenant/user claim scoping and audit event.
- Vendor onboarding request persisted in the shared approval-request store; request status is returned for the authenticated subject. Request does not grant vendor privileges.
- Same-origin allowlisted identity and workspace BFF routes.
- Tenant project/environment context through existing workspace APIs.
- Responsive loading, signed-out, validation/error and empty states; light/dark account theme.
- `apps/web` is an independently containerized User Portal application with a multi-stage Dockerfile and Compose service.

Verification on exact PR head:
- Frontend run [42365165804](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165804): typecheck and production build passed; 8 Playwright tests passed.
- API/integration run [42365165817](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165817): 8 EF migrations applied to clean CI PostgreSQL; 75 API tests passed; API container smoke, integrated Compose demo smoke and worker validation passed.
- Duplicate API run [42365162429](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365162429) also passed on the same exact head.

Known limitations:
- Password registration/login are deliberately disabled by the API in Production until a production OIDC provider/account-provisioning flow is configured.
- Email verification, password recovery, refresh/revocation, multi-organization membership and complete scoped RBAC remain shared identity work under Prompt 17.
- Vendor review/approval UI and server-enforced moderator workflow belong to Prompt 10.
- No live payment, production deployment or paid cloud provisioning occurred.

## Immediate next action

1. Review PR #18's API and frontend changes, confirm the exact head remains `384fd1411192cfb0beaefdb44539626af886c4ec`, and merge into `develop` only after review and required checks remain green.
2. After PR #18 is integrated, begin Prompt 10 — Admin Portal Foundation on a separate feature branch. Do not start Prompt 10 automatically before PR #18 integration is resolved.

## Safety and execution

- Preserve all existing branches, commits, PRs, migrations and data.
- No force push, reset, clean, branch deletion or database-volume deletion.
- Do not merge into `main`.
- Do not activate live payments, provision paid cloud resources, perform destructive infrastructure operations or deploy production without explicit approval.
- Record only verified tests and hosted CI results. Simulations must be labelled.
