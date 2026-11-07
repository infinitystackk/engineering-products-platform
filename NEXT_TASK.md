# Next Task

## Current delivery state

- Integration branch: develop.
- Latest develop integration: PR #15 local environment hardening, squash-merged as 51aa914f20f64a1c42ff320a8d500ee698db88e2 after all PR checks passed.
- Stable branch: main. Do not merge into main without explicit owner approval.
- Shared-platform foundation: PR #16 open, branch feat/shared-platform-foundation-review. It is being reconciled with the latest develop after PR #15.
- PR #10 remains closed without merge. Its identity/workspace work was reused selectively; unique IaC generator work remains preserved on its original branch.
- PR #11 Product Factory publishing remains integrated.

## Immediate next actions

1. Verify hosted CI on the reconciled PR #16 head.
2. Fix actual compile, migration, API test, worker, or integrated demo failures.
3. Merge PR #16 into develop only after required checks pass.
4. Continue production identity lifecycle, distributed job execution, provider-specific integration validation, configurable policy enforcement, notifications delivery, and production artifact storage.
5. Then proceed to marketplace commerce (User Portal and Admin Portal) in dependency order.

## Current shared-platform scope

- Identity and tenant/project/environment foundation.
- Tenant-scoped integrations and AES-256-GCM secret storage.
- Versioned workflow definitions and persisted job execution.
- Approval requests, separation of duties, baseline policy evaluation, audit and in-app notifications.
- Tenant-scoped private artifact registry with checksum verification.

Known limits are recorded in IMPLEMENTATION_STATUS.md and services/api/README.md. The current job queue is in-process/single-instance; integration provider validation is not implemented; the policy engine is a fixed baseline; the artifact store is local filesystem storage. Do not describe these as production integrations.

## Safety

Preserve existing branches, PRs, migrations and data. No force push, reset, clean, branch deletion or database-volume deletion. No production deployment, paid cloud provisioning, live payment activation or destructive infrastructure apply without explicit approval.
