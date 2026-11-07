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
