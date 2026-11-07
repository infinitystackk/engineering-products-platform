# Next Task

## Current repository state — 2026-11-07

- Repository: `Ravi-kumar532/engineering-products-platform`
- Integration branch: `develop`
- IaC integration merge commit: `1742c4da3480a9ca4d95e9cea317e622ba9505f1` (subsequent commits update tracking documentation)
- Stable branch: `main`; do not promote to main or deploy production without explicit owner approval.
- PRs #11, #13, #15, #16, #18, #19 and #20 are merged into `develop`.
- PR #10 remains closed without merge. Its unique IaC factory slice was selectively reconciled through PR #20; its old branch is preserved pending final branch-cleanup audit.
- PR #12 and PR #17 remain separate documentation branches; review their current diffs before integrating anything.
- User Portal (Prompt 09) and Admin Portal foundation (Prompt 10) are integrated.

## Latest completed milestone — Multi-cloud Infrastructure Factory

PR #20: https://github.com/Ravi-kumar532/engineering-products-platform/pull/20

- Merged commit: `1742c4da3480a9ca4d95e9cea317e622ba9505f1`.
- Tested PR head: `13ece18917e812368b92cc61a13858f7dec36e48`.
- API catalogue and offline deterministic Terraform ZIP generation for Azure, AWS and GCP network-baseline.
- Strict configuration validation, private CIDR containment, credential/unknown-field rejection, production approval-flag requirement, SHA-256 evidence and generated-file preview.
- Same-origin BFF routes, interactive factory UI and generator tests.
- CI passed: API/PostgreSQL/migrations/Compose [42369339999](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42369339999), Terraform Azure/AWS/GCP [42369339916](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42369339916), frontend and Admin Portal [42369339955](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42369339955).

This is a configuration-generation slice, not a production provisioning system. Terraform CLI validation, plan/apply, executable approval gates, remote-state bootstrap, cost, inventory and drift remain unimplemented. No cloud resources were provisioned.

## Next task

Continue Prompt 19 — Complete Admin Operations. The current branch `feat/admin-operations` adds a role-protected, read-only Operations workspace and API inventory for database connectivity, persisted worker job states, integration metadata and artifact record counts. Secret material and integration configuration are not exposed. Backup state is explicitly unknown; no backup provider is integrated.

This is only the first operational visibility slice, not Prompt 19 completion. Remaining work, in dependency order:
1. Product and catalogue administration beyond existing vendor/listing moderation: lifecycle/configuration, version/release review and safe disable/restore.
2. Marketplace order/refund ledger and sandbox payment reconciliation with signed webhook verification, idempotency and immutable audit evidence; do not activate live payments.
3. Finance-admin payout review/approval with separation of duties, immutable payout ledger and no automatic transfer execution.
4. Integration lifecycle: provider connection tests, credential rotation/revocation and audit; keep secret values in the vault.
5. Worker controls only after a durable queue, atomic leases, retry policy, cancellation and idempotency are implemented.
6. Backup schedules, retention, restore verification, database/storage capacity and health reporting backed by actual configured infrastructure.
7. Complete Admin Portal workflows, API authorization matrix, automated API/Playwright coverage, integrated demo and docs; only mark complete after CI passes on the exact PR head.

Do not rebuild the existing User/Admin Portal foundations or repeat the IaC factory work. Keep PR #24 Kubernetes work separate until its CI and live Kind gates are satisfied; do not claim Kubernetes is integrated from its open PR.

## Safety and execution

- Preserve existing branches, commits, pull requests, migrations and data until each branch is proven fully integrated and no dependent work remains.
- Never force-push, reset, clean, or delete `main` or `develop`.
- Do not merge to `main`.
- Do not activate live payments, provision paid cloud resources, perform destructive infrastructure operations or deploy production without explicit approval.
- Record only verified tests and hosted CI results. Clearly label simulations and configuration-only workflows.

### Prompt 19 progress on `feat/admin-operations`

- Read-only operations inventory: database connectivity, persisted job states, integration metadata and artifact record counts.
- Admin catalogue inventory now filters moderation states and distinguishes public visibility from approval state.
- Approved third-party listings can be disabled/restored with a reason and audit event. Restoration requires a published product/release and an active vendor account/public profile.
- API authorization, secret non-disclosure, listing lifecycle and UI tests have been added; none are claimed passed because the current PR head has no reported CI runs/checks yet.

**Next execution order after PR #25 verification:** complete release lifecycle governance (admin review, release revocation/supersession, immutable artifact retention and customer download authorization); then introduce orders/refunds and sandbox-only payment ledger/webhook reconciliation; then payout approvals with separation of duties; then integration connection checks/credential rotation; finally durable worker controls and verified backup/database/storage operations. Do not introduce real payment capture or payout transfers in this milestone.
