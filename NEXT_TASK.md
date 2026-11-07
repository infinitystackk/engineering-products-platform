# Next Task

## Current delivery state

- Integration branch: develop (stable target for reviewed feature PRs).
- Stable branch: main (do not merge without explicit owner approval).
- Shared-platform implementation candidate: feat/shared-platform-foundation, based on develop commit bd0b70c2f63f688c4bed887cb7f7b6617fcf2345. It contains Prompts 02-08 foundation slices and is not yet integrated.
- Local environment hardening is tracked separately in PR #15. Do not mix its changes into the shared-platform feature branch; reconcile against the latest develop after PR #15 is resolved.
- PR #10 was closed without merge. Its identity/workspace files were used as a source reference; its branch and other unique IaC work remain preserved.

## Immediate next actions

1. Open/verify the shared-platform foundation PR and run hosted API, PostgreSQL migration, worker and Compose checks.
2. Fix every real compile, migration, test or runtime failure before merge.
3. Reconcile the feature branch with the latest develop, preserving PR #15 and all existing Product Factory publishing behavior.
4. Merge only into develop after review and required checks pass.
5. Continue the remaining identity gaps (OIDC account provisioning, verification/recovery, session revocation, MFA and multi-organization memberships) before marketplace commerce.

## Current shared-platform scope

- Identity and tenant workspace foundation.
- Tenant-scoped integrations and AES-256-GCM secret storage.
- Persisted versioned workflow definitions and job execution.
- Approval requests, separation-of-duties, baseline policy evaluation and in-app notifications.
- Tenant-scoped private artifact registry with checksum verification.

Known limits are recorded in IMPLEMENTATION_STATUS.md and services/api/README.md. The current job queue is in-process/single-instance; integration provider validation is not implemented; the policy engine is a fixed baseline; the artifact store is local filesystem storage. Do not describe these as production integrations.

## Safety

Preserve existing branches, PRs, migrations and data. No force push, reset, clean, branch deletion or database-volume deletion. No production deployment, paid cloud provisioning, live payment activation or destructive infrastructure apply without explicit approval.
