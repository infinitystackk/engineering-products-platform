# Security implementation backlog

## Current verified controls
- API container runs as non-root.
- Database port binds to loopback in local Compose.
- PostgreSQL credentials are supplied via environment/.env, with .env.example guidance.
- Product package inspector validates digest, path safety, links/special entries and resource limits.
- Product Factory worker is separate from the public API and deterministic.
- CI uses read-only contents permission and a pinned checkout action.
- No production cloud credentials are stored in repository configuration.

## Required next controls
- OIDC token validation, scoped RBAC and tenant isolation (see IDENTITY_OIDC_RBAC.md).
- Secret scanning, dependency scanning, SAST, container scanning and IaC policy checks as enforced CI gates.
- SBOM and provenance for all published packages and container releases.
- Immutable artifact storage, private quarantine and approved promotion.
- Signed payment webhooks, idempotency and reconciliation before payment entitlements.
- Short-lived, entitlement-checked download URLs and download audit.
- Threat model and security review before production exposure.

## CI credential guidance
The local Compose password and GitHub Actions database password are disposable test-only credentials, not production credentials. Production uses short-lived OIDC/workload identities and secret-manager references. No cloud provisioning is enabled by these templates.


## Marketplace reporting and takedown controls
- Authenticated buyers can submit bounded reports against published free listings using controlled categories; repeat pending reports by the same reporter/listing are rejected.
- Moderators can review pending reports, resolve/dismiss them, or suspend listing visibility. Actions are audited with the report and product identifiers.
- This is an intake and moderation workflow, not an automated malware/secret/licence scanner. Security scan state must remain `not-run` until a real scanner is integrated and evidence is recorded.
