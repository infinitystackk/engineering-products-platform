# Next Task

## Active milestone
Complete and verify the integrated demo, then implement the marketplace and product workflows in dependency order.

## Immediate verification
1. Inspect the newest GitHub Actions runs. Confirm the demo stack smoke test and the new reusable .NET/Pester workflows complete successfully.
2. Fix any failures from actual job logs; do not weaken validation.
3. Run dependency audit against the upgraded Next.js 15.5.28 and add a reproducible npm lockfile. Remediate remaining transitive advisories with compatible updates.
4. Validate Azure DevOps YAML and PowerShell/Pester behavior; keep deployment disabled until OIDC service connection and environment approvals are configured.
5. Reconcile PR #8 -> feature/product-factory-ingestion -> PR #5, plus PR #4, after inspecting all diffs, base/head SHAs, checks and conflicts. Preserve unmerged commits. Keep PR #6 to main open until develop is green and reviewed.

## DevOps pipeline validation milestone (implemented, CI pending)
- Validate pipeline plans using `POST /api/devops/pipelines/validate` and `docs/contracts/pipeline-plan-1.0.schema.json`.
- Confirm latest CI run [42224220456](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42224220456), including the PostgreSQL/API tests and smoke tests for both DevOps and Product Factory endpoints.
- If green, extend this slice with provider-specific reusable template generation and OIDC trust/RBAC configuration checks. Do not execute production deployments.

## IaC product milestone (implemented, CI pending)
- Validate plans using `POST /api/iac/plans/validate` and `docs/contracts/infrastructure-plan-1.0.schema.json`.
- Verify current CI for API/PostgreSQL tests, DevOps regression test, IaC tests and the new IaC HTTP smoke check.
- Next: provider-native Terraform network modules for Azure/AWS/GCP, policy-as-code plan checks and isolated state backend templates. Keep plan/apply disabled until OIDC trust, RBAC and protected environment approvals are configured.

## Product Factory
- Declarative template registry with typed parameter schemas and allowlisted build steps.
- Isolated ephemeral workers, strict resource/time limits, no production credentials.
- Package tests/scans, SBOM/provenance, private quarantine, approval-based publication and immutable release records.

## Marketplace and identity
- OIDC authentication, tenant/org/project membership and scoped RBAC.
- Customer accounts, catalogue detail/version pages, orders, sandbox payment/webhook idempotency, entitlements and signed short-lived downloads.
- Audit every privileged operation and download; add cross-tenant negative tests.

## Engineering modules
Implement a shared module contract and deliver one verified workflow at a time:
1. DevOps pipeline lifecycle and environment promotion.
2. IaC plan/policy/drift with local/demo providers first.
3. Helm chart validation/release lifecycle.
4. ArgoCD/GitOps sync/drift/health and rollback (local cluster or labelled simulation).
5. Monitoring dashboards, alert rules, SLI/SLO and sample telemetry.
6. AIOps correlation and explainable incident recommendations.
7. MLOps dataset/experiment/model registry and evaluation.
8. LLMOps provider/prompt/evaluation/guardrail/cost workflow with mock provider clearly labelled.
9. DBOps migrations, backup/restore and performance workflow against disposable data.

## Completion gate
A clean checkout must start the documented integrated stack; CI, API, Product Factory and browser smoke/E2E tests pass; marketplace and product workflows are connected; OIDC/RBAC/audit are demonstrable; simulations are labelled; all external dependencies and production limitations are documented.
