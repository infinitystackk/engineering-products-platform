# Next Task

Active mission: build the complete Engineering Products Platform per the master prompt and [implementation checklist](docs/MASTER_IMPLEMENTATION_CHECKLIST.md). Maintain working local behavior across milestones; a sample UI or roadmap is not a completed product.

## Immediate work

1. Implement persistent user accounts, tenant membership and least-privilege roles in the existing modular-monolith API/PostgreSQL context.
2. Use vetted password hashing and signed short-lived sessions; keep signing secrets in environment/secret configuration and fail safely when production configuration is missing.
3. Add authentication and tenant/role authorization primitives, keeping public catalogue reads separate from protected account/admin APIs.
4. Add append-only audit events for security-sensitive account and administrative actions.
5. Add schema migration, validation, safe error handling, rate limits and positive/negative API tests.
6. Add frontend registration/sign-in without storing credentials or bearer tokens in localStorage.
7. Verify API/frontend builds and CI; record exact outcomes in progress documentation.

Read `PROJECT_HANDOVER.md`, `PROJECT_STATUS.md`, `NEXT_STEPS.md`, `DEMO_GUIDE.md`, `TECHNICAL_DECISIONS.md`, `AGENTS.md` and `DECISIONS.md` first.

## Safety

Preserve current work and branches, including IaC PR #10. No force-push, reset, clean, or branch deletion. No hardcoded credentials, live payment activation, paid infrastructure, cloud apply or production deployment without explicit owner approval. External adapters must show disconnected status when unconfigured. Prefer localhost Compose for final presentation while no hosting target is configured.
