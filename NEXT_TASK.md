# Next Task

Active mission: build the complete Engineering Products Platform per the master prompt and [implementation checklist](docs/MASTER_IMPLEMENTATION_CHECKLIST.md). Maintain working local behavior across milestones; a sample UI or roadmap is not a completed product.

## Completed milestone: identity foundation

The branch now has tenant and user persistence, password hashing, short-lived signed HTTP-only sessions, tenant-admin authorization, security audit events, rate-limited Development-only password registration/login, and a same-origin account page. API and frontend tests exercise registration, login, cookie auth, role-protected tenant access, weak-password rejection and production route gating. Production requires a configured signing key and does not enable local password endpoints. OIDC/SSO, account recovery, email verification, MFA, invitations, revocation and tenant switching remain open.

## Immediate work

1. Add tenant-scoped projects and environments with PostgreSQL persistence and CRUD APIs.
2. Enforce tenant ownership and least-privilege access in every project/environment query and mutation; add cross-tenant negative tests.
3. Add account/tenant administration and shared audit/event primitives needed by the product workspaces.
4. Update the console to list and manage persisted projects/environments, replacing its local-only selector state.
5. Verify migrations, API tests, frontend/browser tests and integrated Compose smoke in hosted CI; update status with run links and exact limitations.
6. Continue with the marketplace account → sandbox checkout → entitlement workflow once tenant resource isolation is tested.

Read `PROJECT_HANDOVER.md`, `PROJECT_STATUS.md`, `NEXT_STEPS.md`, `DEMO_GUIDE.md`, `TECHNICAL_DECISIONS.md`, `AGENTS.md` and `DECISIONS.md` first.

## Safety

Preserve current work and branches, including IaC PR #10. No force-push, reset, clean, or branch deletion. No hardcoded credentials, live payment activation, paid infrastructure, cloud apply or production deployment without explicit owner approval. External adapters must show disconnected status when unconfigured. Prefer localhost Compose for final presentation while no hosting target is configured.
