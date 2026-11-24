# Master Platform Implementation Checklist

This checklist tracks the full Engineering Products Platform mission. A capability is complete only when its working path, persistence/security boundary, automated evidence and documentation exist. Sample or roadmap entries are not completed products.

## Shared platform foundations

- [x] First-party identity foundation: persisted tenants/users/audit events, hashed passwords, short-lived signed HTTP-only sessions, tenant-admin authorization, Development-only password auth and same-origin account UI. OIDC and recovery controls remain incomplete.
- [x] Tenant-scoped projects and environments with persisted CRUD, session-derived scoping, cross-tenant denial tests and audit events. Console integration remains open.
- [ ] Shared integration configuration and secret references; no credential values in ordinary records or logs.
- [ ] Workflow status, notifications and audit evidence shared by products.
- [ ] Local Compose startup, migrations, safe development seed, health and browser walkthrough.

## Product workspaces

| Product | Working local scope to deliver | External boundary |
| --- | --- | --- |
| Marketplace | Search, categories, details, authenticated account, cart, sandbox order, entitlement and authorized download | Payment processor stays sandbox; object storage requires a configured private store |
| Product Factory | Templates, validated requests, bounded isolated build, package inspection, SHA-256, SBOM/provenance where available, quarantine and publish approval | Untrusted builds receive no production credentials |
| DevOps | Persisted pipeline definitions, YAML generation/validation, safe local workflow execution, logs, environments and approval records | GitHub/Azure DevOps adapters require configured identity and repositories |
| IaC Factory | Provider-native generation, validation, review plans, isolated state metadata and environment controls | Cloud planning/apply, cost, inventory and drift require execution infrastructure; apply stays gated |
| Kubernetes / ArgoCD | Manifest validation, local inventory and GitOps application sync/status workflows | Cluster/ArgoCD actions require a configured local or remote endpoint |
| Helm | Chart templates, values, validation, deterministic package and version history | Cluster release requires configured cluster/Helm runtime |
| Monitoring | Real local health/metrics/log adapters, dashboards, alerts and incident records | External telemetry/notification services remain disconnected until configured |
| AIOps | Persisted events, deduplication/correlation, explainable anomaly/RCA suggestions and approval-tracked remediation | AI suggestions remain distinct from verified actions |
| MLOps | Dataset metadata, experiments, training/evaluation definitions, model registry/versioning and lifecycle | Actual training/deploy requires a configured execution adapter |
| LLMOps | Provider references, prompt/version registry, evaluation results, token/cost/latency tracking and guardrails | Secret values never enter database records or API responses |
| DBOps | Connection references, inventory, schema/migration metadata, health and safe auditable operations | Backup/restore and destructive SQL remain disabled unless configured and approved |

## Verification and delivery gates

- [ ] Frontend typecheck, build, browser tests and responsive/console-error walkthrough.
- [ ] Backend build, unit/API/integration tests and PostgreSQL migration tests.
- [ ] Tenant/RBAC negative authorization tests for all protected paths.
- [ ] Product Factory extracted-package tests, secret/archive safety, SBOM/provenance and scanner coverage.
- [ ] Terraform format/validate for generated and checked-in source; no live apply in CI.
- [ ] Compose build/start, migrations, seed, health, front-to-back checks and end-to-end workflows.
- [ ] Final local URL, API health URL, screenshots, walkthrough evidence and accurate capability matrix.

## Current position — 2026-11-07

- Current checkout is `codex/multicloud-infra-factory`; IaC PR #10 is open as a draft against `develop`. Identity and tenant workspace APIs are implemented on this branch.
- The IaC slice generates network-baseline configuration offline for Azure/AWS/GCP. It does not execute Terraform or provision cloud resources.
- Migration, 74 API tests, API container and endpoint smoke passed in hosted run [42289581701](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42289581701). Frontend end-to-end checks are still running. The console still uses local project/environment selector state. Local API/Compose verification is unavailable because this host has .NET 8 and no Docker. Customer commerce and product workflows beyond existing validation/package foundations remain unimplemented. Hosting target is unspecified; use localhost for final presentation if the environment supports it.
- OIDC/SSO, recovery, email verification, MFA, invitations, session revocation, tenant switching, full tenant RBAC and frontend project/environment management remain open. Do not present the identity slice as production-ready.

## Sequence

1. Complete shared identity integration and security boundary review.
2. Connect the console to persisted tenant projects/environments and add protected administrative workflows.
3. Marketplace account → sandbox order → entitlement/download vertical slice.
4. Product Factory template → isolated build → inspect → quarantine/approve/publish vertical slice.
5. Functional DevOps and IaC workflows with explicit external-adapter status.
6. Kubernetes/ArgoCD and Helm local validation/package workflows.
7. Monitoring and AIOps event-to-incident workflows.
8. MLOps and LLMOps registry/evaluation workflows.
9. DBOps inventory and safe operational workflow.
10. Integrated verification, localhost runtime, screenshots, walkthrough and status evidence.

## Current `main` update — 2026-11-25

The implementation checklist above remains authoritative for incomplete capabilities; the 2026-11-07 branch identity and IaC work has since been selectively integrated onto `main`. Verified locally: 75 backend tests passed before the latest two constraint/publication tests were added; a fresh PostgreSQL migration path and EF snapshot consistency check passed; frontend typecheck/build passed; npm audit returned zero vulnerabilities. Rerun the suite after the two new tests before recording final results. The local Playwright headless browser install stalled. This is not a production launch approval or readiness claim. OIDC, commerce, artifact quarantine and approval, secure downloads, multiple product workflows, and operational production setup remain open.
