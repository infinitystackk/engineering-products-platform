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

## Mandatory product catalogue acceptance — added 2026-11-07

The permanent 14-product requirements are in `docs/PRODUCT_CATALOGUE_REQUIREMENTS.md`; the evidence-based audit is in `docs/PRODUCT_CATALOGUE_COMPLETION_MATRIX.md`. These govern all subsequent prompts and milestones. Do not treat workspace routes or marketplace listings as completed products.

### Next product-focused increment

After this acceptance-documentation PR is integrated, begin the Kubernetes Management product as a vertical slice because it is a missing operational product and a dependency for Helm, GitOps and DevOps delivery:

1. Inspect the latest `develop` source and existing identity, tenant, secret, integration, job, approval, audit and artifact abstractions. Do not duplicate them.
2. Define a versioned Kubernetes product contract and domain model for tenant-owned cluster connections, provider/type, endpoint metadata, credential/secret references, lifecycle, health observations and inventory snapshots. Never persist or return raw kubeconfig/token/client secrets.
3. Implement tenant-scoped API operations for registering, listing, testing and disabling cluster connections, with deny-by-default authorization, secret-reference validation, audit and rate limits.
4. Implement a real Kubernetes API adapter using configured credentials resolved through the existing secret boundary; connection tests and read-only cluster/namespace/node/workload inventory must call the actual configured cluster. Keep write operations disabled until explicit approval and policy controls exist.
5. Add additive EF migration, focused domain/API/adapter tests, cross-tenant and secret-redaction tests, frontend workspace backed by these APIs, local reproducible demo using an explicitly local disposable cluster, and deployment/operations docs.
6. Clearly distinguish a connected live cluster from a simulated/demo cluster. Do not claim Kubernetes support for AKS/EKS/GKE until provider-specific connection behavior is verified.
7. Run exact API, migration, frontend and Compose CI; update the completion matrix with commit/run evidence and blockers. Do not provision or modify paid/production clusters.

Do not restart Prompts 09–10, repeat the IaC configuration generator, or divert to cosmetic console work. Preserve `main` and `develop`; no production deployment or destructive cluster action without explicit owner approval.


## Immediate blocker — GitHub Actions initialization (2026-11-08)

Do not start additional product implementation or merge open PRs until hosted CI can execute steps and expose logs. The isolated smoke workflow is in draft PR #27 (run 42411922653; retry job 128521850678); both attempts failed with zero steps and HTTP 404 `BlobNotFound` log retrieval. Root cause remains unresolved; runner assignment, initialization and log retention cannot be distinguished from the available API.

Required administrator investigation: repository/organization Actions policies and runner groups; account billing, spending/usage limits and restrictions; environment approvals; hosted runner availability/capacity; and GitHub service-side job/runner telemetry. Escalate to GitHub Support with run 42411922653 and jobs 128521705061 / 128521850678 if settings and quota are normal.

After a successful smoke test, run full CI on exact PR heads. Preserve the mandatory 14-product catalogue acceptance. Integration candidates remain PR #22 (requirements baseline), #24 (Kubernetes), #25 (partial Admin Operations), and #26 (main-only Kubernetes tests). PR #24 already contains more extensive versions of the two test files also changed by #26; reconcile test coverage rather than overwriting either side. No merge or branch cleanup is authorized until checks/reviews are verifiable.
## Current product milestone — Kubernetes Management vertical slice (2026-11-07)

Branch: `feat/kubernetes-cluster-management`

Implemented pending CI verification:
- Tenant-scoped cluster connection model and inventory snapshot model with additive migration `20261107180000_AddKubernetesManagement`.
- Tenant-admin API routes for registration, encrypted service-account token storage/rotation, connection test, read-only namespace/node/pod/deployment inventory, snapshot metadata and disabling a platform connection.
- Generic Kubernetes REST adapter with explicit operator host allowlisting, HTTPS-only origin validation, standard TLS validation, redirects disabled, 12-second client timeout, 2 MiB response cap and 500-item per-kind cap.
- Audit events and tenant-scoped persistence.
- User Portal Kubernetes workspace and same-origin BFF routes.
- Least-privilege ClusterRole/ServiceAccount/ClusterRoleBinding manifest and onboarding documentation.
- API adapter/integration tests and Playwright workspace journey added; results must be verified by hosted CI before marking the product tested.

### Immediate next action

Open/update the PR, inspect all CI jobs and fix every failure. Do not merge while CI is failing or unverified. After CI passes, verify a real connection to a disposable Kubernetes cluster using the supplied read-only RBAC manifest and a short-lived service-account token; record the cluster/runtime and test evidence. The current Playwright test uses mocked API responses and is not a live-cluster demonstration.

### Remaining Kubernetes work after this slice

- Provider-specific connection setup guidance/adapters for AKS, EKS and GKE; kubeconfig/client-certificate and private CA support with safe trust configuration.
- Durable credential rotation lifecycle, expiry visibility and connection health monitoring.
- Paginated inventory, namespace-scoped access modes, resource detail views and historical snapshot retention controls.
- Approval/policy-controlled write operations only after a separate security review; no cluster mutation in this milestone.

Do not start Helm/GitOps execution until the Kubernetes API contract, CI and a live read-only cluster demonstration are verified. Preserve `main` and `develop`; no production or paid cluster actions.
- Cluster registrations now optionally associate with an active tenant-owned project; cross-tenant/archived project references are rejected. Snapshot retention is capped at 50 per cluster.
- Added a local Kind configuration and non-destructive bootstrap script that applies read-only RBAC and issues a one-hour token. The live cluster recipe is documented but has not been executed or verified in this session.
### Prompt 19 progress on `feat/admin-operations`

- Read-only operations inventory: database connectivity, persisted job states, integration metadata and artifact record counts.
- Admin catalogue inventory now filters moderation states and distinguishes public visibility from approval state.
- Approved third-party listings can be disabled/restored with a reason and audit event. Restoration requires a published product/release and an active vendor account/public profile.
- API authorization, secret non-disclosure, listing lifecycle and UI tests have been added; none are claimed passed because the current PR head has no reported CI runs/checks yet.

**Next execution order after PR #25 verification:** complete release lifecycle governance (admin review, release revocation/supersession, immutable artifact retention and customer download authorization); then introduce orders/refunds and sandbox-only payment ledger/webhook reconciliation; then payout approvals with separation of duties; then integration connection checks/credential rotation; finally durable worker controls and verified backup/database/storage operations. Do not introduce real payment capture or payout transfers in this milestone.
