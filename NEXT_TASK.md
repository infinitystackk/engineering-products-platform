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

Resume the user's remaining roadmap at Prompt 19 — Complete Admin Operations. First inspect the current specification, roadmap text and merged Admin Portal implementation; map each requirement to existing code and tests, then implement only missing work. Do not rebuild Prompts 09–10 or repeat the IaC factory slice.

## Safety and execution

- Preserve existing branches, commits, pull requests, migrations and data until each branch is proven fully integrated and no dependent work remains.
- Never force-push, reset, clean, or delete `main` or `develop`.
- Do not merge to `main`.
- Do not activate live payments, provision paid cloud resources, perform destructive infrastructure operations or deploy production without explicit approval.
- Record only verified tests and hosted CI results. Clearly label simulations and configuration-only workflows.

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
