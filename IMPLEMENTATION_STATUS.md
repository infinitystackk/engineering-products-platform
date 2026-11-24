# Implementation Status

## Master mission and current work — 2026-11-07

The active objective is full platform implementation plus a verified local running application, tracked in [MASTER_IMPLEMENTATION_CHECKLIST.md](docs/MASTER_IMPLEMENTATION_CHECKLIST.md). This is a multi-milestone effort; this file and `NEXT_TASK.md` are continuation state, not completion evidence.

## Identity foundation — implemented on draft PR #10

Adds PostgreSQL tenants, users and security audit events; ASP.NET password hashing; 15-minute signed JWT sessions in HttpOnly SameSite=Strict cookies; authentication and tenant-admin policy; per-IP auth rate limiting; Development-only password registration/login; a same-origin Next.js account page; and identity API/browser tests. Production password endpoints return 503 until an OIDC provider is implemented, and production startup requires a configured signing key. The identity API/browser tests passed; the CI local-stack container now explicitly selects Development. Local API/Compose tests remain unavailable because this host has .NET 8 and no Docker. OIDC/SSO, recovery, email verification, MFA, invitations, revocation and tenant switching remain incomplete.

## Tenant workspace API — implemented on draft PR #10

Adds project and environment list/detail/create/update/archive endpoints with PostgreSQL persistence, validated slugs/tiers, session-derived tenant scoping, cross-tenant 404 behavior and audit events. Migration, all 74 API tests, API image, endpoint smoke and integrated Compose smoke passed in run [42289581701](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42289581701); Terraform module validation passed. The frontend end-to-end run is still in progress. The console has not yet been connected to persisted projects/environments. Local API/Compose tests remain unavailable because this host has .NET 8 and no Docker.

## IaC factory vertical slice — implemented on draft PR #10

Feature branch `codex/multicloud-infra-factory` adds API-backed Azure/AWS/GCP capability data, network-baseline-only package generation, input/private-CIDR validation, a ZIP download and generated-file preview in the IaC workspace. PR #10 CI passed: API/PostgreSQL/Compose, worker, checked-in Terraform modules and all 7 Playwright tests. Generated-code CLI validation and plan/apply/approval execution, state bootstrap, cost, inventory and drift remain unavailable. See [Infrastructure Factory scope](infrastructure/terraform/INFRASTRUCTURE_FACTORY.md). PR #10 remains draft; no production deployment occurred.

Follow-up commit `5bdfd603ea79a91fed70891a3c96619f5119e570` accepts aligned subnets whose ranges include either boundary of the configured network and adds regression cases. `git diff --check` passed. CI passed on the subsequent documentation head `c5b1bb008809a38760f086e672d110426a8e9635`: frontend/typecheck/build/Playwright [42282304650](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42282304650), API/PostgreSQL/tests/container/endpoint and integrated Compose smoke [42282304633](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42282304633), and Terraform validation [42282304504](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42282304504). The API tests could not run locally because this host has .NET SDK 8.0.129 while the project targets .NET 10.

Last updated: 2026-11-07
Integration branch: `develop`
Stable branch: `main`

## Current milestone
The frontend-first integrated demo is implemented and merged to `develop`; PR-head Playwright and Compose smoke checks pass. Continue from the API/Catalogue/Product Factory foundation toward the broader marketplace and engineering control plane. The merged governing specification is `docs/PROJECT_SPECIFICATION.md`.

## Implemented foundations (repository evidence)
- [x] ASP.NET Core 10 API, PostgreSQL, EF Core migrations and health endpoints.
- [x] Product Registry identity/version metadata and read-only Catalogue list/category/detail API.
- [x] Product Manifest v1.0 contract, JSON Schema and deterministic validation.
- [x] ZIP/TAR.GZ inspection, SHA-256 validation, unsafe path/link/special-entry rejection and resource bounds.
- [x] Separate .NET 10 deterministic ZIP Product Factory worker with sidecar manifest and reproducibility tests.
- [x] Product template v1.0 schema, versioned cloud-foundation fixture, allowlisted tool/operation validator, bounded validation API and negative/positive test cases.
- [x] DevOps pipeline plan v1.0 schema and fixture, provider/environment/stage allowlist validator, API endpoint, production approval/federated identity checks, and unit/API tests.
- [x] IaC infrastructure plan v1.0 schema/fixture, Azure/AWS/GCP and module/resource allowlists, remote encrypted/locked state checks, production approval checks, bounded API endpoint, unit/API tests and CI smoke coverage.
- [x] Provider-native Terraform network-baseline modules for Azure (VNet/subnets), AWS (VPC/private subnet) and GCP (VPC/subnet), with outputs, typed inputs, provider version constraints and CI fmt/init/validate matrix. No live apply performed.
- [x] Demo seed workflow that builds a sample package and inserts published product/release/catalogue metadata.
- [x] Next.js storefront foundation connected to Catalogue API.
- [x] Searchable engineering portfolio page for DevOps, IaC, ArgoCD, Helm, Monitoring, AIOps, MLOps, LLMOps, DBOps and Product Factory.
- [x] Responsive motion/graphics styling, CSS reduced-motion handling and mobile layouts.
- [x] Next.js upgraded from 15.5.9 to 15.5.28 following current upstream security updates.
- [x] Reusable GitHub Actions .NET workflow; integrated into API/worker validation.
- [x] Azure DevOps staged validation/development deployment template. Actual cloud deployment is deliberately gated pending protected environment, OIDC service connection and approval configuration.
- [x] PowerShell configuration module, validated script and Pester tests/workflow.
- [x] Multi-cloud provider mapping, environment/state isolation and OIDC guidance.
- [x] OIDC/RBAC/tenant-isolation design contract and security implementation backlog.
- [x] Governing merged project specification and repository audit.

## CI evidence
- Run [42221788426](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42221788426): API/PostgreSQL job passed after explicit shell command fix; demo stack job later failed in the storefront/seed smoke step.
- Run [42222003615](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42222003615): API/PostgreSQL job passed. Demo stack built and started, but the smoke-test step remained stuck; subsequent commits bound curl and total retry duration.
- Pester workflow run [42222832319](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42222832319) passed. Latest full CI run [42222986690](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42222986690) is queued for the Product Factory validator and integrated demo changes; do not mark those changes green until it finishes.
- Previous failed demo attempts exposed migration entrypoint invocation; the Compose migration and seed containers now use explicit Bash entrypoints.
- Dependency upgrade: Next.js 15.5.28. npm transitive audit and lockfile reproducibility still need a completed verification run.

## Not yet implemented or not yet verified
- OIDC runtime configuration, customer identity, complete scoped RBAC and tenant isolation across product APIs; tenant-scoped projects/environments and protected admin APIs.
- Marketplace customer accounts, orders, sandbox payment provider/webhooks, entitlements and secure downloads.
- Product Factory declarative templates, allowlisted build orchestration, hardened isolation, quarantine, SBOM/provenance and approved publishing.
- Complete product workflows for MLOps, AIOps, DBOps, LLMOps, ArgoCD, Helm, Monitoring and IaC; current portfolio cards are a discovery/roadmap surface, not proof of those workflows. DevOps and IaC now have functional plan-validation slices but no pipeline execution, infrastructure plan generation or provider apply adapters.
- Real Azure/AWS/GCP provision/apply adapters, policy-as-code enforcement, drift detection, environment root modules and remote backend provisioning.
- Real Azure DevOps OIDC deployment integration and protected environment approval configuration.
- Full local integrated browser walkthrough and browser-console review on a Docker host; CI Playwright and Compose smoke pass. SAST/secret/container/IaC scanning gates, end-to-end threat review and production operations also remain outstanding.

## Branch safety
- Keep `main` and `develop`.
- PR #4/#5 are closed as superseded; their branches remain intact and their Catalogue/Product Factory foundations are on `develop`.
- `main` is now an ancestor of `develop` through merge commit `9ad2fb9`; the merge introduced no source-tree changes.
- PR #6 is open, mergeable, and ready for review. API/PostgreSQL, worker, Compose smoke, Terraform, PowerShell, frontend typecheck/build, and Playwright passed on the release candidate. Human review of the release diff remains required before merge.
- Do not force-push shared branches or deploy production resources as part of this release PR.

## Safety boundaries
- No production deployment or paid cloud provisioning without explicit approval.
- Payments remain sandbox-only.
- No public artifact upload or download before quarantine, authorization and audit controls are implemented.
- Simulated integrations must be labelled as simulations.

## Current main integration — 2026-11-25

This section supersedes the older branch-specific snapshots and CI notes below where they conflict.

- Current commit before this work: `06c1f92` on `main`, one commit ahead of `origin/main`; the work in progress selectively ports compatible work from the preserved `codex/multicloud-infra-factory` branch without switching to or merging it.
- Catalogue: pricing/currency, public published-only search, category filtering, sorting, bounded pagination, product details, release version/date and artifact SHA-256 are implemented. Details explicitly identify absent license, compatibility, release-note, checkout and download support.
- Identity/workspaces: Development-only registration/login, password hashing, short-lived HTTP-only signed cookie, tenant-admin-protected project/environment CRUD/archive, audit events, and cross-tenant 404 behavior are implemented. Production registration/login fail closed until an OIDC provider is configured. Password recovery, email verification, invitations, MFA, user membership, platform admin workflows and OIDC are not implemented.
- IaC Factory: offline Azure/AWS/GCP network Terraform package generation is wired through the API and console, with input validation and deterministic downloadable ZIP. It does not run Terraform, contact providers, provision state or perform cloud actions.
- Product Factory remains a deterministic package builder plus manifest/archive inspection and demo seed. Upload-to-private-quarantine, scanners/SBOM/provenance, human approval, release lifecycle management and controlled publication are not implemented. The seeded package is demo data, not evidence of a production approval workflow.
- Current local verification: full API/worker suite passed 78/78 against a disposable PostgreSQL 16 database; migrations from empty schema and the catalogue constraint migration applied; EF reported no pending model changes; frontend TypeScript check and Next.js 15.5.29 production build passed; a prior dependency audit reported zero vulnerabilities.
- Package outputs for an existing product version are immutable: identical rebuilds are idempotent and changed content cannot replace the existing archive. Demo catalogue seeding is restricted to Development and refuses to rewrite a different published artifact.
- The `/about` experience presents the approved platform history, supplied impact figures, and future ecosystem direction. It links to the existing catalogue and labels future capabilities as vision rather than current functionality.
- Not verified: existing-main-schema upgrade sequence, local Playwright browser execution (the browser installation/download has not completed), full Compose integration, and production deployment. No cloud apply or production deployment was performed.
- Current launch classification: **not yet launch-ready**. Commerce/payments, secure entitlements/downloads, OIDC production identity, quarantine and release approvals, high-assurance operational security, and full product workflows are open. No public deployment or push was made.
- The named pricing stash remains `engineering-catalog-pre-main-wip-2026-11-24`; keep it until its original eight-file patch is independently confirmed in committed history. The original feature branch remains unchanged.


## Frontend-first demo milestone (in progress)
- [x] Existing Next.js 15.5.28/React 19/TypeScript storefront and portfolio preserved.
- [x] Shared engineering console and nine route-specific workspaces added under `apps/web`.
- [x] Overview metrics, sample telemetry, product tables, product-specific metrics, contextual controls and quick actions.
- [x] Deterministic demo datasets and browser localStorage persistence; operations are explicitly simulated.
- [x] Command palette, notifications, project/environment selectors, theme toggle, responsive styling and reduced-motion support.
- [x] Storefront/portfolio entry links, frontend build workflow and integrated Compose route smoke checks.
- [x] `PROJECT_STATUS.md`, `FRONTEND_DEMO_PLAN.md`, `DEMO_PROGRESS.md` added.
- [x] Latest frontend and integrated Compose workflows pass on the PR #9 source head; see the verified update below.
- [x] CI Playwright coverage and all nine route checks pass. Local browser inspection covered console, catalogue, IaC action and all nine workspace URLs; full-stack responsive/console-error review still needs a Docker-capable host.

## Verified integrated demo update — 2026-11-06

PR #9 merge commit on develop: `09c66d414d0430f142f53d7e19083f7c1b788d87`; merged source head: `22bb405387e16d1d6fc1694334dd0fc82e80a34b`. The internal API fetch failure was the ASP.NET `AllowedHosts` filter rejecting Compose host `api`; the allowlist now includes it.

- Frontend/Playwright CI [42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484): passed.
- API/PostgreSQL migration/tests, integrated Compose smoke, and Product Factory worker CI [42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418): passed. Duplicate run [42244051266](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244051266): passed.
- Compose smoke confirms API HTTP 200 from the web container, seeded product in server-rendered home, and console/catalogue/all nine workspace routes.
- Local npm lint/typecheck and production build passed; npm audit reports zero vulnerabilities with PostCSS 8.5.23 locked. Browser inspection checked console overview, index, IaC simulated action and all nine routes. Local Compose/backend/Playwright remain unverified here because Docker, .NET 10 and Playwright Chromium are unavailable.
- The storefront is read-only. Console telemetry, selectors and actions are sample/local; plan/template validation APIs are real backend behavior. Payments, customer accounts, orders, secure downloads, cloud applies and external provider execution are not implemented.
