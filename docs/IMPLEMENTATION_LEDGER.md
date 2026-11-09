# Implementation Ledger — Verified Repository Baseline

**Audit date:** 2026-11-07  
**Repository:** `Ravi-kumar532/engineering-products-platform`  
**Governing specification:** [PROJECT_SPECIFICATION.md](PROJECT_SPECIFICATION.md)  
**Audited integration commit:** `develop` — `bd0b70c2f63f688c4bed887cb7f7b6617fcf2345`  
**Stable branch:** `main` — `0343ab2d2e6d2acd755d3b936152787803069ebb`  
**Audit scope:** GitHub remote repository, current branch refs, source tree, selected implementation files, tests, workflows and pull requests. No local checkout was available; local uncommitted changes and local runtime state are therefore unknown.

This ledger records the integrated `develop` baseline separately from work that exists only on an open feature branch. A capability is not marked integrated merely because it exists in a PR or a design document.

## 1. Executive baseline

The repository is a **.NET 10 modular-monolith API and worker, PostgreSQL/EF Core persistence, and Next.js 15 / React 19 / TypeScript web application**, with Docker Compose, GitHub Actions, an Azure DevOps pipeline, Terraform provider modules and PowerShell automation.

The integrated baseline contains:
- ASP.NET Core API, PostgreSQL persistence/migrations, liveness/readiness health checks.
- Product Registry and read-only Catalogue, product manifest/schema validation, package inspection and deterministic ZIP worker.
- Product Factory vendor draft, ZIP upload, checksum/manifest/archive validation, private filesystem quarantine and publisher-controlled publication (merged by PR #11).
- DevOps pipeline-plan validation and IaC plan validation.
- Azure, AWS and GCP network-baseline Terraform modules and CI validation.
- Next.js storefront/catalogue and a nine-workspace engineering console. The workspace dashboards largely remain demo/sample experiences, not operational product implementations.
- Docker Compose integrated demo, GitHub Actions validation, Azure DevOps validation/deployment-gate template, and PowerShell module/tests.

**Important separation:** PR #10 (`codex/multicloud-infra-factory`) remains open and draft against `develop`. Its identity/session, tenant workspace, console workspace integration and API-backed IaC configuration generator are not part of the audited `develop` commit. PR #10 is 17 commits ahead and 6 behind current `develop`, with a diverged comparison; it must be reconciled and reviewed before those features are treated as integrated.

PR #11, which adds the Product Factory authenticated publishing path, was merged into `develop` at the audited commit.

## 2. Products and modules

| Product/module | Integrated implementation | Remaining work |
|---|---|---|
| Storefront / Catalogue | Next.js storefront, searchable portfolio, catalogue API list/category/detail, product catalogue pages | Full marketplace purchase lifecycle, customer-facing product/release details and commercial flows |
| Product Registry | Product identity, versioned release records, lifecycle/status, catalogue listing reference | Registry governance, release lifecycle management, immutable artifact policy and broader admin APIs |
| Product Factory | Template JSON validation; vendor-owned draft; bounded ZIP upload; manifest, checksum and archive inspection; quarantine; publisher revalidation and catalogue publication | Declarative template catalogue/parameter execution, isolated build orchestration, malware/secret/license scans, SBOM, provenance, signing, production object storage, release revocation and authorized download |
| DevOps | Versioned pipeline-plan schema/fixture, allowlist validation for provider/environment/stages, deployment declaration and approval/federated-identity checks | Pipeline execution, repository integrations, build/test/scan/artifact/release workflows, approvals, promotion, rollback and execution history |
| IaC / Cloud | Infrastructure-plan contract/validator; Azure/AWS/GCP network-baseline Terraform modules; typed inputs/outputs and provider constraints; checked-in module CI validation | API-backed generated packages exist on PR #10 only; Terraform CLI validation of generated packages, full root modules, state bootstrap, plan/policy/approval/apply, inventory, drift and cost |
| Kubernetes / ArgoCD | Workspace/portfolio entry and demo surface only | Cluster connections/inventory, namespaces, real manifest apply, ArgoCD app/sync/health/history/rollback |
| Helm | Workspace/portfolio entry and demo surface only | Chart authoring/repositories, values validation, package/versioning and cluster release/rollback |
| Monitoring | Workspace/portfolio entry and sample telemetry UI | Real metrics/logs/traces, adapters, dashboards, alerts, routing, SLI/SLO and incidents |
| AIOps | Workspace/portfolio entry and sample incident UI | Persisted events, correlation, anomaly/RCA, explainable recommendations and approval-controlled remediation |
| MLOps | Workspace/portfolio entry and illustrative model UI | Dataset/version, experiment, training/evaluation, registry, approval, deployment, lineage and monitoring workflows |
| LLMOps | Workspace/portfolio entry and illustrative provider/prompt UI | Provider adapters, model/prompt registry, evaluation, guardrails, tracing, usage/cost, routing/fallback and deployment |
| DBOps | Workspace/portfolio entry and sample database UI | Database adapters/inventory, schema/migration, backup/restore, performance, capacity, access and approval workflows |
| Shared identity / tenancy | Product Factory endpoints on `develop` validate externally issued JWTs and enforce vendor/publisher role policies | No integrated platform user/organization/session lifecycle, OIDC onboarding/configuration contract, tenant membership or general-purpose RBAC in audited `develop`. First-party Development-only identity/session work and tenant workspace APIs are present on open PR #10 only |
| Integrations / secrets | Configuration placeholders and OIDC/federation guidance in docs/pipelines | Reusable connection registry, secure credential references/secret manager, rotation, connection tests and audit |
| Workflow engine | Product-specific request validation and publishing transitions | Shared persisted definitions/executions/jobs, retries, timeouts, cancellation, idempotency, approvals, logs, notifications and audit transitions |
| Administration / commerce | Product publisher role is enforced for publication | Customer/vendor lifecycle, organizations, cart, checkout, sandbox payments/webhooks, orders, entitlements, subscriptions/refunds and secure downloads |

## 3. Completed functionality — integrated on `develop`

### API and data
- ASP.NET Core 10 minimal API and EF Core 10 / Npgsql 10 with PostgreSQL 16.
- Source-controlled EF migrations and PostgreSQL readiness health check.
- Product Registry entities for products/releases and Catalogue listing records.
- Product manifest v1.0 validation and JSON Schema contracts.
- ZIP/TAR.GZ inspection with checksum, unsafe path/link/special-entry and resource-bound checks.
- Product Factory publishing API: JWT bearer authentication, separate `vendor` and `product-publisher` policies, vendor-owned drafts, multipart ZIP upload, SHA-256 verification, manifest checks, private quarantine, duplicate-version protection, publisher revalidation and catalogue publication.
- DevOps pipeline-plan validation and IaC infrastructure-plan validation endpoints.
- Product Factory template validation endpoint.
- Database configuration is required outside the explicit `Testing` environment; test hosts may use EF Core InMemory.

### Product Factory boundary
- Uploaded archives are inspected as untrusted data and are not executed.
- The current artifact adapter is private local filesystem storage with quarantine and private published paths. It is not a production object-storage integration.
- Publishing is a role-gated metadata/state transition with revalidation; it is not a complete isolated build or software-supply-chain pipeline.

### Frontend
- Next.js 15.5.28, React 19.1.1 and TypeScript 5.9.3.
- Storefront, portfolio, catalogue list/detail and engineering console routes.
- Nine engineering workspace surfaces: DevOps, IaC, ArgoCD, Helm, Monitoring, AIOps, MLOps, LLMOps and DBOps.
- Responsive styling, reduced-motion support and deterministic demo data.
- Product and engineering workspace sample data/actions must not be described as real provider execution.

### Infrastructure and automation
- Docker Compose for PostgreSQL, migrations, API, Product Factory demo seed/worker and web application.
- GitHub Actions workflows for API/PostgreSQL/Compose, frontend/Playwright, Terraform modules, PowerShell/Pester and reusable .NET validation.
- Terraform network-baseline modules for Azure, AWS and GCP.
- Azure DevOps YAML for validation and a gated development deployment stage; its deployment step remains an explicit placeholder until a protected environment and OIDC service connection are configured.
- PowerShell configuration module and Pester tests.

## 4. Incomplete and missing capabilities

### Shared platform
- OIDC provider onboarding/configuration and integrated identity lifecycle.
- Session renewal/revocation and logout invalidation; password recovery, email verification, MFA and invitations.
- Organizations, memberships, project-scoped roles/permissions and authorization policy matrix.
- Tenant isolation across all product data, artifacts, background jobs and integrations.
- Shared integration registry, secret references, credential rotation and provider connection tests.
- Shared workflow/job engine, approval records, notifications and cross-product audit timeline.

### Marketplace
- Customer and vendor account portals beyond the Product Factory vendor/publisher API boundary.
- Product detail commercial metadata, cart, checkout, sandbox payment adapter, signed webhook verification/idempotency/reconciliation.
- Orders, invoices, entitlements, subscriptions/refunds and purchase history.
- Authorized download service with entitlement enforcement, short-lived signed URLs, expiry/revocation, rate limits and audit.

### Product Factory
- Declarative template catalog and validated parameterized generation.
- Ephemeral isolated worker execution with allowlisted tools, resource/time/network limits and no production credentials.
- Extracted-package tests and security scans (malware, secrets, dependency/license).
- SBOM, provenance, signing/verification, retention and revocation.
- Production private object storage and authenticated artifact delivery.

### Engineering products and cloud
- Persisted, product-specific workflows and real adapters for all nine workspaces.
- DevOps pipeline execution, repository/CI provider integration, release promotion and rollback.
- IaC full environment roots, remote-state bootstrap/locking/encryption, generated package Terraform CLI validation, plan/policy/approval/apply, drift, inventory and cost.
- Kubernetes/ArgoCD/Helm operations against configured clusters.
- Real telemetry and incident/event pipelines.
- MLOps, LLMOps and DBOps registries and operational lifecycle workflows.

### Production operations
- Production hosting target, DNS/TLS/HTTPS deployment and release process.
- Production identity provider, managed secret store, private object store and backup/recovery.
- Complete security scanning/threat model, SLOs/alerting, incident response and disaster-recovery verification.
- Branch rulesets/protection and required status checks.

## 5. Architecture and dependencies

### Current architecture
- **Frontend:** Next.js App Router, React and TypeScript under `apps/web`.
- **API:** ASP.NET Core 10 minimal API under `services/api/EngineeringProducts.Api`.
- **Persistence:** EF Core 10 / Npgsql and PostgreSQL 16; migrations under the API project.
- **Worker:** separate .NET 10 deterministic Product Factory package worker under `services/product-factory`.
- **Contracts:** JSON Schemas and fixtures under `docs/contracts`, `shared/schemas`, `shared/templates` and `products/*/examples`.
- **Infrastructure:** Docker Compose, Terraform provider modules, GitHub Actions, Azure Pipelines and PowerShell.
- **Architectural direction:** modular monolith first; transport -> application -> domain, with infrastructure behind interfaces. Do not split services without evidence and an ADR.

### Notable dependency versions
- Next.js 15.5.28; React 19.1.1; TypeScript 5.9.3; Playwright 1.56.1.
- .NET target framework net10.0; ASP.NET Core / EF Core 10.0.13; Npgsql EF provider 10.0.3.
- PostgreSQL 16; Terraform CI image 1.8.5.
- The API uses JWT bearer authentication and role claims for Product Factory publishing. Production identity-provider configuration and role provisioning remain deployment dependencies.

## 6. Tests and CI evidence

### Test inventory
- API xUnit project: `services/api/EngineeringProducts.Api.Tests`.
- Tests cover API endpoints, deterministic package generation, infrastructure-plan validation, pipeline-plan validation, manifest validation, package inspection, product-template validation and Product Factory publishing authorization/upload/rejection/ownership behavior.
- Frontend Playwright suite: `apps/web/e2e/console.spec.ts`.
- PowerShell Pester suite: `scripts/powershell/tests/Platform.Automation.Tests.ps1`.
- GitHub Actions workflows: `compose-validation.yml`, `web-validation.yml`, `iac-validation.yml`, `powershell-validation.yml`, `reusable-dotnet.yml`.

### Latest verified hosted evidence inspected
- PR #10 head `14dde9383957d51c4d47b412bc27abf197a6c1b1`: the PR description records successful frontend typecheck/build/10 Playwright tests (run [42291527916](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42291527916)), API/PostgreSQL/74 API tests/worker/Compose smoke (run [42291521011](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42291521011)), and checked-in Terraform validation (run [42291527922](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42291527922)). These runs validate the PR #10 source head, not the current `develop` merge state.
- PR #11 source commit `8e1d2c2fddcf2919c2972005eb436b2330efcd7d`: frontend validation run [42358818036](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42358818036) passed. API/PostgreSQL and worker jobs passed in run [42358818039](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42358818039), but the integrated demo job failed at **Start demo stack**; the subsequent smoke step was skipped. The failed step was a host-port bind collision: Docker could not bind `127.0.0.1:8080` because the address was already in use. PR #13 addresses this by making host bindings configurable and assigning CI ports `18080` (API) and `13000` (web).
- PR #11 was merged into `develop` at `6a185d20b944d3a291c6f9d478632be55857dc08` despite that Compose job failure. Re-run/fix the integrated stack workflow on the current develop head.
- Hosted CI evidence is not equivalent to a local runtime/browser walkthrough. No local Docker/.NET/Node execution was performed in this audit.

## 7. Git and change state

Remote refs visible during this audit:
- `main`: `0343ab2d2e6d2acd755d3b936152787803069ebb` (stable).
- `develop`: `6a185d20b944d3a291c6f9d478632be55857dc08` (integration; includes PR #11).
- `codex/multicloud-infra-factory`: `14dde9383957d51c4d47b412bc27abf197a6c1b1`.
- `feature/product-publishing` is the source branch recorded for merged PR #11.

Pull requests:
- [PR #10](https://github.com/Ravi-kumar532/engineering-products-platform/pull/10) is open and draft, head `codex/multicloud-infra-factory`, base `develop`. It contains 17 commits ahead and is 6 commits behind current `develop`; compare reports **diverged**. Do not treat it as merged or assume it can be fast-forwarded without reconciliation.
- [PR #11](https://github.com/Ravi-kumar532/engineering-products-platform/pull/11) is merged into `develop`.
- [PR #13](https://github.com/Ravi-kumar532/engineering-products-platform/pull/13) was merged into `develop` at `bd0b70c2f63f688c4bed887cb7f7b6617fcf2345` after both workflow runs passed all three jobs. The merge contains configurable Compose host ports; default local ports remain unchanged.

Branch protection:
- GitHub branch metadata reported `protected: false` for `main`, `develop` and the PR #10 feature branch. Required checks/rulesets were not enabled at the time of inspection.

Local state:
- No local Git checkout was mounted to this session. Local current branch, staged/unstaged/untracked files and local-only commits cannot be inspected. Remote GitHub refs and PR state above are verified; they are not a claim about a developer's local working tree.

## 8. Security and integration gaps

1. **Identity integration:** Product Factory relies on an externally issued JWT with `sub` and role claims. Issuer/audience configuration, key discovery/rotation, claim mapping and role provisioning need deployment-level validation. The first-party identity/session implementation exists on PR #10, not in the audited develop tree; it must be reconciled with the Product Factory JWT contract rather than implemented twice.
2. **Authorization coverage:** vendor ownership and publisher-role checks protect the Product Factory publishing path. General customer/vendor/admin permissions, tenant/project scope and authorization on all future product APIs are not integrated on develop.
3. **Artifact supply chain:** ZIP inspection and SHA-256 are present, but no malware/secret/license scan, SBOM, provenance attestation or signature verification. The local filesystem adapter is not production object storage. No public download endpoint should be enabled before entitlement checks and short-lived URL controls exist.
4. **Untrusted execution:** uploads are not executed, which is safe for the current slice. A future build runner needs an isolated ephemeral boundary, allowlisted commands, strict resource/network limits and zero production credentials.
5. **Sessions/secrets:** no platform session lifecycle or revocation is integrated on develop. Do not put credential values in DB records, logs, templates or CI artifacts; use external secret management and short-lived identity.
6. **Infrastructure:** Terraform CI validates checked-in network modules; no live apply or cloud account access is performed. Apply, destructive actions, state and production changes require explicit approval and protected environments.
7. **CI/repository governance:** PR #11's merged develop head currently has a failed integrated Compose start job; branch protection is disabled. Configure required checks/rulesets and repair/re-run the demo workflow.
8. **Demo truthfulness:** most product workspaces use sample/demo data and simulated actions. Label these clearly and do not report them as live telemetry, deployment, model training, database operations or cloud provisioning.

## 9. Recommended next milestone

**Prompt 02 — Identity and authentication integration (reconciliation-first), not a greenfield rewrite.**

Before adding new identity code:
1. Reconcile PR #10's 17-commit feature branch with the two newer `develop` commits, preserving both the merged Product Factory publishing work and the feature branch history. Resolve the identity contract so the existing Product Factory bearer-token validation uses the same configured issuer, audience, subject and role semantics as the platform identity boundary.
2. Review the PR #10 session issuer, Development-only password endpoints, cookie/BFF behavior and tenant claims for production-safe OIDC integration. Add a real OIDC authority contract; do not enable password auth in production.
3. Add/verify invalid issuer, audience, signature, expiry, missing subject, missing role, role separation, cookie/session, logout/revocation and anonymous-access tests.
4. Verify identity behavior end-to-end through the browser, Next.js same-origin BFF, API and PostgreSQL; current E2E stubs alone are not sufficient evidence of the full path.
5. Re-run all PR checks and integrated Compose smoke on the reconciled latest head. Keep the PR draft until all checks pass and a review is complete.

After Prompt 02 is integrated, proceed to Prompt 03 multi-tenant RBAC and then Prompt 04 projects/environments. Do not rebuild the workspace selector/API or the IaC network generator from scratch; PR #10 already contains those slices and they should be reviewed/reconciled as existing work.

## 10. Audit limitations

- This is a remote source/metadata audit. It does not inspect local uncommitted changes, run local builds/tests, start Docker Compose, execute Terraform, or inspect live deployed infrastructure.
- PR #11's Compose startup failure was subsequently traced to the host-port 8080 collision described above.
- Production cloud accounts, OIDC issuer/client, secret store, object storage, payment provider, cluster endpoints, hosting target and DNS/TLS configuration are not verified as available.


## 11. Repository integration recovery — 2026-11-07

This section records the follow-up recovery work. It does not change the audited `develop` baseline or mark open-PR work as integrated.

### PR #13 — Compose host-port collision

- PR: [#13](https://github.com/Ravi-kumar532/engineering-products-platform/pull/13), base `develop`, head branch `fix/compose-demo-host-port-collision`.
- Current PR head: `8f3714384f6b099f37123011f984f45040b11382`; base: `6a185d20b944d3a291c6f9d478632be55857dc08`.
- The PR contains three commits with the same message (the branch history is retained; no history rewrite was performed). Its three-file diff is limited to `.github/workflows/compose-validation.yml`, `docker-compose.demo.yml` and `docker-compose.yml`.
- Root cause from PR #11 job logs: Compose failed to bind `127.0.0.1:8080` because the host address was already in use.
- Fix: configurable API/web host bind and port variables; CI smoke checks use API `127.0.0.1:18080` and web `127.0.0.1:13000`. Internal service-to-service traffic remains on `api:8080`. Default local ports remain 8080/3000.
- Hosted run [42360604540](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42360604540): all three jobs passed, including Compose config validation, PostgreSQL readiness, API/PostgreSQL migration and test job, worker build, integrated demo startup and storefront/catalogue/workspace smoke test.
- Duplicate run [42360615735](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42360615735): demo smoke and worker jobs passed; API/PostgreSQL job was still in progress at the time of this ledger update. Therefore one complete PR #13 run is green, but the duplicate run is not yet terminal. PR #13 remains open and unmerged.

### PR #10 — reconciliation analysis

- PR: [#10](https://github.com/Ravi-kumar532/engineering-products-platform/pull/10), base `develop`, head `codex/multicloud-infra-factory`.
- Head commit: `14dde9383957d51c4d47b412bc27abf197a6c1b1`; current `develop`: `6a185d20b944d3a291c6f9d478632be55857dc08`.
- GitHub compare reports `diverged`, 17 commits ahead / 2 behind, merge base `e658dc3a187c0b74fcecf5b7e4175afc6d4e76fb`. The six develop-side commits since the merge base include the Product Factory publishing integration from PR #11 (source commit `8e1d2c2fddcf2919c2972005eb436b2330efcd7d` and merge into develop), plus PR #13's three feature commits and merge commit.
- PR #10's original hosted checks on its own head passed: API/PostgreSQL [42291521011](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42291521011) and [42291527985](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42291527985), frontend [42291527916](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42291527916), and Terraform validation [42291527922](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42291527922). These are pre-reconciliation checks, not evidence for a merged tree.
- PR #10 adds first-party Development-only identity/session endpoints, JWT session issuer, tenant/workspace entities/APIs, two EF migrations, account UI/BFF, persisted workspace UI, and offline Azure/AWS/GCP network package generation.
- The current develop tree includes the Product Factory changes that are not present in the PR #10 merge base. Shared files requiring deliberate integration include `Program.cs`, `PlatformDbContext.cs`, `PlatformDbContextModelSnapshot.cs`, `EngineeringProducts.Api.csproj`, `ApiEndpointTests.cs`, `apps/web/app/page.tsx`, `apps/web/app/globals.css`, `apps/web/e2e/console.spec.ts`, `docker-compose.demo.yml`, `.github/workflows/compose-validation.yml`, `services/api/README.md`, and the status/continuation docs. PR #10's `Program.cs` version does not register the current Product Factory publishing service/artifact store and would replace the JWT issuer/audience configuration with its local cookie-session issuer unless intentionally composed. Its `PlatformDbContext` version omits Product Factory release check constraints, artifact storage/evidence columns and the corresponding model details now present on develop. These are semantic integration conflicts, not just text conflicts.
- Critical integration concerns: preserve PR #11's product-release constraints and package-inspection/storage DI when adding PR #10's identity/session DI; merge EF model/snapshot state rather than replacing it; retain product publishing migration and verify ordering of PR #10's identity/workspace migrations (the identity migration currently shares a timestamp prefix with the Product Factory migration); combine API endpoint tests; and retain the latest PR #13 host-port smoke-test behavior when reconciling Compose/workflow changes.
- PR #10's existing CI runs validate only the old feature head. No reconciled combined tree has been built or tested.
- No local Git checkout is mounted in this session. A safe three-way merge/rebase with code-level conflict resolution and local .NET/Node/Docker verification cannot be performed here. No commits, refs, or PR #10 files were changed; no force-push, reset, clean or merge was attempted.

### Recovery decision

- PR #13: both workflow runs for head `8f3714384f6b099f37123011f984f45040b11382` completed successfully across all three jobs. PR #13 was merged to develop at `bd0b70c2f63f688c4bed887cb7f7b6617fcf2345`.
- PR #10: reconciliation remains blocked. Current compare against `develop` reports 17 commits ahead / 6 behind, merge base `e658dc3a187c0b74fcecf5b7e4175afc6d4e76fb`, and GitHub `mergeable_state: dirty`. Current `develop` is `bd0b70c2f63f688c4bed887cb7f7b6617fcf2345`. Preserve the existing branch and PR; do not merge it into develop or treat its feature work as integrated.
- PR #11 and PR #12 remain preserved. No changes were made to `main`.
- Prompt 00 is not complete. PR #13 is resolved and integrated; PR #10 reconciliation and its combined-tree validation remain outstanding. Prompt 01 and unrelated product development remain out of scope.


### Post-merge verification

- PR #13 merged successfully; merge commit: `bd0b70c2f63f688c4bed887cb7f7b6617fcf2345`.
- `develop` now points to that merge commit. PR #11 remains merged. PR #12 remains open/draft and its ledger branch is preserved.
- PR #10 head remains `14dde9383957d51c4d47b412bc27abf197a6c1b1`; no PR #10 commits or refs were changed.


### Updated PR #10 divergence after PR #13

The current GitHub comparison after the PR #13 merge is still `diverged`: 17 ahead / 6 behind, merge base `e658dc3a187c0b74fcecf5b7e4175afc6d4e76fb`. GitHub reports `mergeable_state: dirty`. PR #10's original CI was green on its old head (API/PostgreSQL including migrations, API tests and container smoke; frontend typecheck/build/Playwright; Azure/AWS/GCP Terraform module formatting/init/validate). No result exists for the combined current-develop + PR #10 tree.


### Latest CI refresh — 2026-11-07

- PR #13's two pull-request workflow runs on head `8f3714384f6b099f37123011f984f45040b11382` are terminal-success: [42360604540](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42360604540) and [42360615735](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42360615735). Each completed the API/PostgreSQL/migrations job, integrated demo smoke job, and worker validation job successfully.
- The post-merge workflow on merge commit `bd0b70c2f63f688c4bed887cb7f7b6617fcf2345`, run [42360905344](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42360905344), was still in progress at this refresh. Worker validation had passed; integrated demo startup and PostgreSQL readiness were in progress. No failure had been reported at the time checked. Do not represent this post-merge run as complete.
- PR #13 is closed/merged; its exact feature head and three-file change list are preserved above. Current `develop` remains `bd0b70c2f63f688c4bed887cb7f7b6617fcf2345`.
- PR #10's four original workflow runs remain terminal-success on its old feature head only. No newer run or combined-tree validation exists. Its current GitHub compare remains 17 ahead / 6 behind, merge base `e658dc3a187c0b74fcecf5b7e4175afc6d4e76fb`, state `diverged`; PR reports `mergeable_state: dirty`.
- Commit ancestry and file inventory show PR #10's IaC generator, identity endpoints/session issuer, tenant/workspace endpoints and frontend work remain unique to PR #10; PR #11 and PR #13 did not integrate those feature commits. The Product Factory implementation from PR #11 is instead present on develop and must be preserved when resolving shared API/EF/Compose files.
- PR #12 remains open/draft with its ledger branch preserved. This ledger update is recorded on that existing branch only; it is not yet part of develop.
# Implementation Ledger

Last updated: 2026-11-07

This ledger tracks verified integration state. Code on a feature branch is not considered integrated until its PR is reviewed, CI passes, and it is merged into develop.

## Governing references

- Specification: PROJECT_SPECIFICATION.md
- Detailed repository baseline and historical audit: PROJECT_AUDIT.md
- Current status: ../IMPLEMENTATION_STATUS.md
- Next action: ../NEXT_TASK.md

## Current branch and PR state

| Item | State | Notes |
|---|---|---|
| develop | Integration branch | IaC integration merge commit `1742c4da3480a9ca4d95e9cea317e622ba9505f1` (subsequent commits update tracking documentation); do not merge to main automatically |
| main | Stable branch | No changes authorized |
| PR #10 | Closed without merge | Original branch preserved; identity/workspace work was superseded by merged foundations. Its unique IaC factory slice was reconciled selectively and integrated through PR #20. |
| PR #11 | Merged | Product Factory publishing foundation |
| PR #12 | Open/draft | Original audit ledger branch preserved |
| PR #13 | Merged | Configurable Compose host ports |
| PR #15 | Merged | CI run 42361445819 passed; squash-merged into develop as 51aa914f20f64a1c42ff320a8d500ee698db88e2 |
| PR #16 | Merged | Shared identity, tenant/workspace, secrets, integrations, jobs, approvals, notifications and artifact-registry foundation; merge commit 874d2e551d635a83cc7a9c84a5631e6055998b42 |
| PR #17 | Open | Documentation/status update PR; preserve pending review |
| PR #18 | Merged | User Portal foundation; merge commit `277d0ef1064461e7987f476dfc11bd1b55ad7c7d` |
| PR #19 | Merged | Admin Portal foundation; merge commit `5356c81753068b48f85a78f18bc33057946a5668` |
| PR #20 | Merged | IaC factory integration; merge commit `1742c4da3480a9ca4d95e9cea317e622ba9505f1`; exact PR head `13ece18917e812368b92cc61a13858f7dec36e48`; all hosted CI passed |

## Milestone ledger

| Prompt | Capability | Status | Evidence / outstanding work |
|---|---|---|---|
| 00 | Repository recovery and integration | Partial | PR #13 resolved; PR #10 closed unmerged. Preserve branch and remaining IaC generator work. |
| 01 | Local integrated environment | In progress | Separate PR #15; verify latest CI and Compose demo before marking complete. |
| 02 | Identity and access foundation | Candidate implemented | Development/Testing local password sessions, HttpOnly cookie, external bearer compatibility, rate limiting. Production OIDC onboarding, email verification, recovery, MFA, refresh/revocation remain. |
| 03 | Tenant/project/environment foundation | Candidate implemented | Tenant-scoped project/environment APIs and cross-tenant negative tests. Current user model supports one tenant; multi-organization membership and full scoped RBAC remain. |
| 04 | Integration Hub | Candidate implemented | Tenant-scoped provider configuration references secret IDs. Live provider adapters, OAuth and connection verification remain. |
| 05 | Secrets and configuration | Candidate implemented | AES-256-GCM vault, metadata-only API and tenant isolation. External secret stores, rotation and key lifecycle remain. |
| 06 | Workflow orchestration and job engine | Candidate implemented | Versioned workflow definitions, persisted jobs, bounded in-process queue, hosted worker, pending-job startup recovery. Current workflow action is notification creation; distributed durable queue and atomic leases remain. |
| 07 | Approval, policy, audit, notification | Candidate implemented | Tenant-admin approval requests, no self-approval, audit events, in-app notifications and deterministic baseline policy. Configurable policy-as-code and email/webhook delivery remain. |
| 08 | Artifact and package registry | Candidate implemented | Tenant-scoped private filesystem uploads, immutable tenant/name/version metadata, SHA-256 verification and authorized downloads. Production object storage, signed URLs, retention and scanning remain. |
| 09 | User Portal foundation | Implemented on PR #18; integration pending | Account UI reuses existing identity/session and workspace APIs; profile updates and vendor onboarding persist through API; vendor request never grants a role. CI on exact head passed: frontend typecheck/build/8 Playwright tests and API/PostgreSQL/migrations/75 API tests/worker/integrated Compose smoke. Production OIDC, email verification/recovery, refresh/revocation and broad membership/RBAC remain Prompt 17. |

## Feature branch implementation details

Integrated by PR #16 squash commit: 874d2e551d635a83cc7a9c84a5631e6055998b42

Additive migrations introduced on this branch:
- 20261107100000_AddPlatformIdentity
- 20261107120000_AddTenantWorkspaces
- 20261107150000_AddIntegrationAndSecretVault
- 20261107160000_AddWorkflowJobsApprovalsNotifications
- 20261107170000_AddTenantArtifactRegistry

Tests added:
- Identity registration, real local cookie authentication, bearer precedence, tenant workspace isolation and anonymous access.
- Secret encryption and metadata-only responses.
- Integration secret-reference tenant isolation.
- Workflow execution and persisted notification result.
- Approval separation-of-duties and decision notification.
- Baseline production policy decision.
- Artifact checksum and cross-tenant download denial.

Verification passed on PR head a139da1b8b1e0a512dfaf18287e1206ef138c71e: PostgreSQL migrations applied, API tests 73/73 passed, worker build passed, API container and smoke endpoints passed, and integrated Compose demo/storefront/catalogue/workspace smoke passed.

## Global implementation rules

- Reuse completed code; do not recreate existing features.
- Keep the modular monolith unless an ADR justifies service extraction.
- Use additive migrations and preserve existing data.
- Enforce tenant and role authorization server-side.
- Do not expose plaintext secrets or permanent public artifact URLs.
- Never execute untrusted product uploads in the API process.
- Keep payments sandbox-only and cloud provisioning approval-gated.
- Never force-push, reset, clean, delete branches or merge into main without explicit approval.
- Record only tests and CI results actually executed and observed.


## Prompt 09 — User Portal implementation and verification

- Feature branch: `feat/user-portal-foundation`
- Pull request: [#18](https://github.com/Ravi-kumar532/engineering-products-platform/pull/18), draft, base `develop`.
- Exact verified PR head: `384fd1411192cfb0beaefdb44539626af886c4ec`.
- Reused the account-portal and tenant workspace-manager implementation from the preserved PR #10 branch instead of recreating it. The API identity/session and workspace foundations are from merged PR #16.
- Added authenticated `PUT /api/identity/profile`; user and tenant IDs come from validated claims, and successful changes create an audit event.
- Added authenticated `GET/POST /api/identity/vendor-onboarding`; requests are persisted in the existing approval-request store, are scoped to the requesting subject and tenant, and create an audit event. A pending/approved application cannot be resubmitted; rejected requests may be resubmitted. This operation does not grant vendor privileges.
- Added allowlisted same-origin identity/workspace BFF routes. They forward the HTTP-only cookie, restrict paths/methods and correctly preserve 204 responses.
- User Portal includes public storefront entry, account register/login/logout, profile settings, workspace/project/environment context, vendor request/status, responsive loading/error/signed-out states and account light/dark theme. `apps/web` is independently containerized via its own Dockerfile and Compose `web` service; Admin Portal remains a separate future application in Prompt 10.
- API integration tests cover profile persistence, vendor request persistence/status, audit events and anonymous denial. Hosted API run [42365165817](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165817): all 8 migrations applied to a clean CI database; 75 API tests passed; API container smoke, integrated demo smoke and worker validation passed.
- Hosted frontend run [42365165804](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165804): TypeScript typecheck, production build and all 8 Playwright tests passed, including the account UI journey (identity API mocked for the standalone frontend test; API persistence is verified separately by the API integration suite).
- Duplicate push-triggered API run [42365162429](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365162429) also completed successfully on the same exact head.
- An earlier Playwright run exposed that the standalone frontend workflow has no live API; the account UI test was corrected to use deterministic API mocks. The real API persistence and authorization behavior remains covered by API integration tests.
- PR #18 was merged into `develop` at `277d0ef1064461e7987f476dfc11bd1b55ad7c7d`. Prompt 09 is integrated. No production OIDC provider is configured; local password registration/login remain Development/Testing-only.

## Infrastructure Factory integration — 2026-11-07

- PR #20 merged into `develop` at `1742c4da3480a9ca4d95e9cea317e622ba9505f1`; exact tested PR head: `13ece18917e812368b92cc61a13858f7dec36e48`.
- Reconciled only the IaC-specific work from the closed PR #10 branch; did not reintroduce its duplicate identity, tenant or workspace implementation.
- Integrated API provider catalogue and offline deterministic Terraform ZIP generation for Azure, AWS and GCP network-baseline modules; strict input/provider/region/private-CIDR validation; unknown-field/credential rejection; production approval flag validation; SHA-256 evidence; same-origin BFF routes; responsive factory UI; and generator tests.
- Hosted verification on the exact PR head: API/PostgreSQL/migrations/tests and integrated Compose smoke [run 42369339999](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42369339999); Azure/AWS/GCP Terraform module validation [run 42369339916](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42369339916); frontend typecheck/build/Playwright and Admin Portal checks [run 42369339955](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42369339955). All passed.
- Scope remains configuration-only. Terraform CLI validation, plan/apply orchestration, executable approval gates, remote-state bootstrap, cost estimation, deployment inventory and drift detection are not implemented. Only network-baseline is implemented; other catalogue entries are planned. No cloud API calls, resource provisioning or production deployment occurred.

## Mandatory 14-product catalogue audit — 2026-11-07

- Added `docs/PRODUCT_CATALOGUE_REQUIREMENTS.md` as the detailed mandatory acceptance specification and `docs/PRODUCT_CATALOGUE_COMPLETION_MATRIX.md` as the evidence-based product-by-product baseline.
- Audited the existing implementation/status/continuation records and searched the repository for product-specific API implementations. The integrated code has real slices for Product Factory, shared platform foundations, DevOps plan validation and multi-cloud IaC package generation; the remaining engineering workspaces are largely demo/sample surfaces without domain APIs.
- The matrix deliberately separates a frontend route from functional backend/domain behavior and records each acceptance dimension independently. It does not claim all products are implemented or production-ready.
- Current high-value product dependency: Kubernetes Management, which is a prerequisite for meaningful Helm, GitOps and cluster-based DevOps workflows. The next increment is defined in `NEXT_TASK.md`.
- Audit limitation: this session used GitHub remote source/metadata. No local checkout, local uncommitted state, local Docker/.NET runtime, or live provider/cluster credentials were available for inspection or execution.


## GitHub Actions initialization investigation — 2026-11-08

Repository refs re-audited remotely: `main` = `cc6b16e50e390fdc14e7941bbb9a9352df7d8ccd`; `develop` = `28c74fa1c5b9c927b08e07d13acda7521d7bc309`. `develop` is two commits behind `main`; the two main-only commits add `KubernetesApiClientTests.cs` and `KubernetesEndpointTests.cs`.

Open draft PR heads: #22 `6b8919ddac367d1e3dc930ef37dcdb0055883811`; #24 `d6fd7177e90b18aee626c8326dc52286005461ce`; #25 `7420f298b7a027068d1b99242aa5122a1f1df387`; #26 targets `develop` from `main` at `cc6b16e50e390fdc14e7941bbb9a9352df7d8ccd`.

The latest discoverable affected runs remain failures: #22 API run [42393944002](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42393944002); #24 API [42394042122](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42394042122) and frontend [42394042108](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42394042108); #25 API [42395176745](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42395176745) and frontend [42395176687](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42395176687); #26 API [42410844848](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42410844848).

An isolated diagnostic workflow was added on branch `diagnostics/actions-runner-smoke-20261108` in draft PR [#27](https://github.com/Ravi-kumar532/engineering-products-platform/pull/27), commit `195454ff057ad5433fbcfe7a7d7239b1dd9fa3bb`. Run [42411922653](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42411922653) created job `128521705061`; a retry created job `128521850678`. Both attempts concluded failure with zero recorded steps. Job-log retrieval returned HTTP 404 `BlobNotFound`. The same PR event also triggered API run [42411922662](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42411922662), whose jobs likewise have zero recorded steps and `BlobNotFound` logs.

This is evidence of job creation followed by failure before any recorded step, but does not distinguish runner assignment failure, runner initialization failure, or GitHub log retention/provisioning failure. Repository workflow files inspected use standard `ubuntu-latest` / `ubuntu-24.04` runners, least-privilege `contents: read`, pinned checkout action references and local reusable workflow references. No repository workflow defect is established. Repository/organization Actions settings, billing/quota, environment protection, runner groups/capacity and GitHub service-side telemetry are not exposed by the available GitHub integration; these were not verified.

Control evidence: older API run [42365565269](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365565269) and frontend run [42365565259](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365565259) have recorded setup/checkout/test steps and retrievable logs. This confirms hosted execution and log retrieval worked for those earlier runs, not that current runner service/account state is healthy.

No production workflow, branch protection, security scan, application code, existing PR branch or shared branch was modified. No PR was merged. Reviews queried for PRs #22–#27 returned no submitted reviews. CI recovery remains blocked pending administrator-side Actions/runner/billing investigation or GitHub Support telemetry.
## Kubernetes Management — first functional vertical slice — 2026-11-07

- Added tenant-owned Kubernetes cluster connections and inventory snapshots with additive migration `20261107180000_AddKubernetesManagement`; updated `PlatformDbContext` and model snapshot.
- Added tenant-admin endpoints for cluster registration, list, token rotation, connection test, read-only inventory, snapshot metadata and disabling the platform connection. Cluster service-account bearer tokens are encrypted through the existing secret vault and are never returned by API responses.
- Added a generic Kubernetes REST client for version/namespaces/nodes/pods/deployments with an explicit operator hostname allowlist, HTTPS origin and port validation, normal TLS certificate validation, disabled redirects, timeout and response/item caps.
- Added audit events, tenant scoping, same-origin Next.js BFF, Kubernetes workspace UI, read-only RBAC manifest, onboarding docs, API client tests, API endpoint tests and Playwright workflow coverage.
- Verification status: awaiting hosted CI on the feature PR. Playwright uses mocked API responses; no real cluster connection or cluster modification is claimed. Provider-specific AKS/EKS/GKE, kubeconfig/client certificates, private CA handling and all write operations remain out of scope.
- Added optional project association to cluster connections; active project ownership is checked against the authenticated tenant and project selection is available in the UI.
- Added optional project-scoped cluster ownership and a bounded latest-50 inventory snapshot retention policy.
- Added a local Kind demo configuration and bootstrap script for a loopback-only API endpoint with read-only RBAC and a one-hour token; live execution remains unverified.

## Admin Operations — first operational inventory slice (feature branch only)

Branch: `feat/admin-operations`; not merged into `develop`.

- Reuses the existing Admin Portal, admin authorization policy and persisted shared-platform entities.
- Adds cross-tenant, role-protected read-only visibility into database connectivity, job states, integration metadata and artifact record counts.
- Integration metadata responses deliberately omit secret material, configuration JSON and secret identifiers.
- Backup status remains unknown because no backup provider integration or restore evidence exists.
- Job mutation controls remain blocked until the queue is durable and supports atomic leases, idempotency, retries and cancellation.
- API tests and frontend build/Playwright have not been verified on this branch. No CI pass is claimed.
- This is not completion of Prompt 19; financial, catalogue lifecycle and infrastructure maintenance workflows remain.


### Admin catalogue lifecycle increment (feature branch only)

- Existing vendor onboarding, listing review, and user suspension controls are reused.
- Added audited listing visibility disable/restore for approved third-party catalogue entries. Restoration checks published product lifecycle, published release existence, and active vendor/account/profile state.
- Listing moderation status remains distinct from public visibility; no release or artifact is deleted or revoked by this action.
- API and Playwright tests added but not yet run. PR #25 remains unmerged and must pass CI before integration.


## Infrastructure & Cloud Engineering — persisted workspace management increment (feature branch only, 2026-11-09)

Branch: `feature/infrastructure-workspaces-develop`; not merged into `develop` or `main`.

- Added a tenant-owned `InfrastructureWorkspace` persistence model and additive PostgreSQL migration in schema `platform_iac`, including provider/status constraints, tenant/project foreign keys and tenant/name/status uniqueness.
- Added tenant-admin-only create/list/read/update/archive APIs. Saving or updating a workspace reuses the existing Azure/AWS/GCP network-baseline generator for validation and SHA-256 package integrity evidence.
- Workspace actions emit audit events; project association is accepted only when the project belongs to the authenticated tenant and is active. Cross-tenant reads return not found.
- Added authenticated same-origin Next.js BFF routing and Infrastructure Factory controls to save, load, update and archive persisted workspace configurations.
- Added API tests for persistence, tenant isolation, invalid CIDR rejection, foreign-project rejection, archive behavior and role authorization.
- Added product documentation and updated the completion matrix. This is persisted configuration management only; it does not execute Terraform or provision cloud resources.
- GitHub Actions run [42621745555](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42621745555) failed with all three jobs showing no recorded steps and no logs URL. This is not evidence of a source-code test failure, and it is not a successful validation result. The branch's compile, migration, API tests, frontend build/Playwright and local integrated demo remain unverified.
- Remaining Infrastructure scope includes Terraform CLI execution and isolated workers, durable jobs, provider identity/OIDC, state bootstrap/locking/recovery, plan artifact and policy/approval gates, guarded apply/destroy, inventory, drift, cost, lifecycle, first-party marketplace publishing and purchase flows.

- Added a Playwright contract test for the Infrastructure Factory workspace save/load/update/archive UI flow using deterministic mocked BFF responses; this does not replace API/database integration testing.


## Infrastructure & Cloud Engineering — durable Terraform validation worker increment (feature branch only, 2026-11-09)

- Added a PostgreSQL-backed `platform_iac.execution_jobs` table and tenant-scoped API to enqueue, list and inspect validation jobs for saved Infrastructure workspaces.
- Job claiming uses PostgreSQL `FOR UPDATE SKIP LOCKED`; multiple worker replicas cannot claim the same pending row. Startup recovery requeues interrupted jobs once and fails repeatedly interrupted jobs. Maximum attempts: two.
- Added a separate .NET 10 worker container with Terraform CLI 1.10.5. It verifies the package SHA-256, restricts extracted file names to the generator's allowlist, applies archive/file-size limits and executes `terraform fmt -check -recursive`, `terraform init -backend=false` and `terraform validate`.
- Compose hardening: non-root UID 10001, read-only root filesystem, no-new-privileges, all Linux capabilities dropped, bounded PIDs/CPU/memory, and ephemeral tmpfs work directories. The worker receives no cloud provider credentials. Terraform Registry access is currently required for provider plugin initialization.
- Added UI validation action/status polling and API/Playwright contract tests. The Playwright test uses mocked BFF responses and is not evidence that a live worker has executed.
- Scope is deliberately validation-only. No plan, apply, destroy, cloud API provisioning or remote state operation is implemented.
- Not verified: worker image build, .NET compile, migration execution, provider download, Terraform fmt/init/validate, API tests, Playwright, or integrated Compose demonstration. Hosted GitHub Actions initialization failures still block trustworthy automated evidence.
- Remaining hardening before production: provider lockfile/checksum pinning, Terraform Registry egress allowlisting, cancellation/manual requeue, durable execution logs, plan artifact storage, policy checks, approval gates and OIDC provider identity.


- Added a dedicated Squid registry proxy service. The worker is attached only to an internal Compose network shared with PostgreSQL and the proxy; it has no direct internet route. The proxy permits HTTPS CONNECT only to `registry.terraform.io` and `releases.hashicorp.com`. Terraform receives only the proxy/checkpoint environment variables; database credentials are not passed to the Terraform subprocess.
- CI now builds the worker and proxy images, parses the Squid configuration, and checks that both containers start in the integrated Compose demo. These CI assertions remain unverified because runner jobs continue to fail before steps initialize.
