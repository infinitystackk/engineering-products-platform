# Next Task

## Current delivery state

- Integration branch: develop.
- PR #15 local environment hardening: merged after all CI checks passed.
- PR #16 shared-platform foundation: merged as develop commit 874d2e551d635a83cc7a9c84a5631e6055998b42 after hosted CI passed.
- Stable branch: main. Do not merge into main without explicit owner approval.
- PR #10 remains closed without merge. Its identity/workspace work was reused selectively; unique IaC generator work remains preserved on its original branch.
- PR #11 Product Factory publishing remains integrated.

## Next implementation priorities

1. Complete production identity lifecycle: OIDC account provisioning, email verification, recovery, MFA, refresh/revocation and multi-organization membership.
2. Harden shared services: distributed durable job broker and atomic leases, provider-specific integration adapters/validation, secret rotation/external secret managers, configurable policy-as-code, email/webhook delivery, production artifact object storage and signed downloads.
3. Build the User Portal and Admin Portal as separately deployable applications.
4. Complete marketplace catalogue, vendor onboarding, moderation, cart, checkout, sandbox payments, orders, licensing, entitlements, secure downloads, commissions and payouts.
5. Complete all fourteen engineering products with real workflows, Terraform, deployment, security, monitoring, tests and recovery.
6. Complete cross-product integration, end-to-end demonstration and production readiness.

## Current shared-platform limitations

The integrated shared-platform foundation is a verified POC, not yet production complete:
- Identity local password flow is Development/Testing only; production OIDC provisioning and account lifecycle are outstanding.
- User accounts currently belong to one tenant; multi-organization membership is outstanding.
- Job queue is in-process/single-instance; a distributed durable broker and atomic leases are required.
- Integrations store configuration and secret references; live provider adapters and connection checks are outstanding.
- Secret vault uses AES-256-GCM key version 1; key rotation and cloud secret-manager adapters are outstanding.
- Policy is a deterministic baseline, not configurable policy-as-code or an enforced execution gate across products.
- Notifications are in-app only; email/webhook delivery remains.
- Artifact storage is local private filesystem; production object storage, retention, malware scanning and signed URLs remain.

## Safety

Preserve existing branches, PRs, migrations and data. No force push, reset, clean, branch deletion or database-volume deletion. No production deployment, paid cloud provisioning, live payment activation or destructive infrastructure apply without explicit approval.
