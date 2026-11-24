# Implementation Status

Last updated: 2026-11-06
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
- OIDC runtime configuration, customer identity, scoped RBAC, tenant persistence/isolation and protected admin APIs.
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

## Catalogue pricing and storefront update — 2026-11-24 (main)

- Integrated the preserved eight-file pricing/currency WIP into `main`; the named stash remains available and was not popped.
- Added `PriceMinorUnits` and required three-character `Currency` mapping to the EF model snapshot and migration `20261124120000_AddCataloguePricing`. Existing rows receive `0` and `USD`, so the change is additive and preserves existing listing data.
- Catalogue list and detail responses return price and currency. API integration coverage now checks both values on list and detail responses.
- Storefront cards show localized prices and link to `/products/{slug}`. The detail view shows current published version, publication date, summary and price, with API error/not-found states. It explicitly says license, compatibility, release notes, checkout and downloads are not available.
- Updated Next.js to 15.5.29 after `npm audit` identified a moderate advisory for 15.5.28; follow-up audit reported zero vulnerabilities.
- Verified on this host: Next.js production build passes; TypeScript check passes after build; `git diff --check` passes.
- Not verified: .NET API/worker builds and tests (only .NET 8 SDK installed; projects target .NET 10); browser E2E (Playwright Chromium installation did not finish during this run); database migration against PostgreSQL (Docker unavailable). No migration was applied to a database.
- The `main` baseline does not contain the identity/tenant-workspace source that exists on the preserved feature branch. That branch was not merged or modified because the standing Git instruction prohibits merging it into `main`; identity/tenant functionality therefore remains an integration gap on `main`.
- This update does not make the full platform production launch-ready. Commerce, identity and tenant authorization, secure downloads, quarantine/approval, and several engineering product workflows remain incomplete as described above.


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
