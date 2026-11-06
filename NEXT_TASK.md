# Next Task

Active mission: build the complete Engineering Products Platform per the master prompt and [implementation checklist](docs/MASTER_IMPLEMENTATION_CHECKLIST.md). Maintain working local behavior across milestones; a sample UI or roadmap is not a completed product.

## Completed milestone: identity foundation

The branch now has tenant and user persistence, password hashing, short-lived signed HTTP-only sessions, tenant-admin authorization, security audit events, rate-limited Development-only password registration/login, and a same-origin account page. API and frontend tests exercise registration, login, cookie auth, role-protected tenant access, weak-password rejection and production route gating. Production requires a configured signing key and does not enable local password endpoints. OIDC/SSO, account recovery, email verification, MFA, invitations, revocation and tenant switching remain open.

## Completed milestone: tenant workspace API

The API supports persisted project list/detail/create/update/archive and environment list/create/update/archive. Tenant scope comes only from the signed session, and cross-tenant reads and writes return 404. The PostgreSQL migration and 74 API tests passed in hosted CI run [42289581701](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42289581701).

## Immediate work

1. Connect console project/environment selectors to these APIs and add create/manage interactions with clear sign-in behavior.
2. Add member invitation and scoped roles after the identity-provider boundary is designed; do not expand the current single-user tenant role model implicitly.
3. Define shared product workflow records and audit transitions so DevOps, IaC and Factory views can use persisted tenant context.
4. Build the marketplace account → sandbox checkout → entitlement workflow on the tenant/auth foundation.
5. Continue the Product Factory template → isolated build → inspect → quarantine/approve/publish vertical slice.
6. Preserve explicit disconnected/sandbox states for provider and payment adapters without credentials.

Read `PROJECT_HANDOVER.md`, `PROJECT_STATUS.md`, `NEXT_STEPS.md`, `DEMO_GUIDE.md`, `TECHNICAL_DECISIONS.md`, `AGENTS.md` and `DECISIONS.md` first.

## Safety

Preserve current work and branches, including IaC PR #10. No force-push, reset, clean, or branch deletion. No hardcoded credentials, live payment activation, paid infrastructure, cloud apply or production deployment without explicit owner approval. External adapters must show disconnected status when unconfigured. Prefer localhost Compose for final presentation while no hosting target is configured.
