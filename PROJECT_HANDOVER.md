# Project Handover — Engineering Products Platform

Audit date: 2026-11-06 (UTC)
Repository: https://github.com/Ravi-kumar532/engineering-products-platform
Audited ref: `develop`
Audited HEAD: `d95210a7ddd9c7818084f75416a4be447231dec8`

## Mission and scope

A modular-monolith engineering-products marketplace and engineering control plane. The long-term scope includes storefront/catalogue, Product Factory, customer identity and scoped authorization, orders/payments/entitlements/secure downloads, and product workspaces for MLOps, AIOps, DBOps, LLMOps, DevOps, ArgoCD, Helm, Monitoring and IaC. Multi-cloud foundations and secure delivery are supporting capabilities.

The current delivery priority is the frontend-first localhost integrated demo. Keep demo data deterministic and visibly simulated. Do not claim real cloud, Kubernetes, database, model-provider, payment or deployment operations.

## Repository state verified from GitHub

- Default branch: `main`.
- `develop` HEAD: `d95210a7ddd9c7818084f75416a4be447231dec8`.
- `main` HEAD: `d7281d9bc1046d91f0fb0889ddc5e6e6939831da`.
- Branches observed: `main`, `develop`, `feature/api-persistence-foundation`, `feature/catalogue-product-registry`, `feature/deterministic-product-factory`, `feature/docker-postgres-foundation`, `feature/product-factory-ingestion`.
- GitHub branch metadata reported all observed branches as not protected. This is not a policy recommendation; protection/rulesets should be configured by repository administrators.
- Open PRs: #6 develop → main; #4 catalogue registry → develop; #5 Product Factory ingestion → develop (draft); #8 deterministic package worker → feature/product-factory-ingestion (draft).
- Closed/merged PRs: #1, #2, #3, #7.
- No branch or PR was changed as part of this handover.
- The GitHub API exposes committed refs and files, not the user's local checkout. Local dirty/untracked/deleted files cannot be determined remotely. Run `git status --short` locally before any checkout, reset, clean or branch operation.
- `PROJECT_HANDOVER.md`, `NEXT_STEPS.md`, `DEMO_GUIDE.md` and `TECHNICAL_DECISIONS.md` are being added on `develop`; their commits will be newer than the audited source HEAD. Verify the new final HEAD after this handover.

### Recent develop commits before handover documentation

- `d95210a` fix(ci): use Playwright-supported Ubuntu 24.04 runner
- `e66fa30` fix(test): account for heading punctuation in navigation E2E
- `1aab0c4` docs(web): update frontend demo coverage and verification state
- `97f5d94` docs(web): track platform views and browser E2E coverage
- `fdb107e` test(web): cover platform navigation destinations
- `e849c07` style(web): add restrained dashboard entrance motion and focus states
- `a3b2fc5` fix(web): keep navigation selection aligned with active workspace
- `18ce27a` feat(web): implement deployments workflows activity integrations and settings views
- `05064ec` ci(web): run browser end-to-end suite after production build
- `d2745e0` test(web): cover product routes and demo interactions with Playwright

## Technology stack

| Area | Verified implementation |
|---|---|
| Frontend | Next.js 15.5.28 App Router, React 19.1.1, TypeScript 5.9.3 |
| Frontend styling | Shared CSS in `apps/web/app/globals.css`; CSS/SVG graphics and motion; no chart library |
| Browser tests | Playwright 1.56.1, config and E2E suite committed |
| API | ASP.NET Core / .NET 10, C# minimal API endpoints |
| Persistence | PostgreSQL 16, EF Core 10.0.13, Npgsql 10.0.3 |
| Product packaging | Separate .NET 10 deterministic Product Factory worker |
| Infrastructure | Docker, Docker Compose, Terraform provider baseline for Azure/AWS/GCP |
| CI/CD | GitHub Actions; Azure DevOps pipeline template |
| Automation | PowerShell module and Pester tests |
| Tooling | Makefile, .NET local tool manifest, npm |

## Repository map

- `apps/web/app/`: Next.js App Router routes.
- `apps/web/components/engineering-console.tsx`: client-side shared console shell and product workspaces.
- `apps/web/lib/demo-data.ts`: typed product metadata, sample rows, chart series, environment/project and initial activity data.
- `apps/web/app/globals.css`: storefront and console styles, responsive rules, transitions and reduced-motion behavior.
- `services/api/EngineeringProducts.Api/`: ASP.NET Core API, catalogue, Product Factory validation, DevOps plan validation, IaC plan validation, EF Core context and migrations.
- `services/api/EngineeringProducts.Api.Tests/`: API/validator/package inspection tests.
- `services/product-factory/EngineeringProducts.ProductFactory.Worker/`: deterministic ZIP builder and demo catalogue seeder.
- `products/`: product category descriptions and example pipeline/IaC/template plans.
- `shared/contracts`, `shared/schemas`, `shared/templates`: shared contracts and versioned schemas/templates.
- `infrastructure/terraform/providers/{azure,aws,gcp}/network-baseline/`: provider-native Terraform network modules.
- `scripts/powershell/`: reusable automation module and Pester tests.
- `.github/workflows/`: frontend, Compose/API, Terraform, PowerShell and reusable .NET workflows.
- `docker-compose.yml`, `docker-compose.demo.yml`, `Makefile`: local PostgreSQL and integrated demo lifecycle.

## Frontend architecture and behavior

Routes present in the audited develop tree:
- `/`: existing catalogue-backed storefront.
- `/products`: existing engineering portfolio page.
- `/console`: shared engineering control-plane overview.
- `/console/products/[slug]`: dynamic product workspace route for nine slugs.
- **Missing route at audit:** no `apps/web/app/console/products/page.tsx` exists. The E2E suite visits `/console/products` as the product catalogue, but the dynamic `[slug]` route catches `products` and renders "Unknown module". This is a confirmed route gap and the immediate frontend fix.

The shared console uses React `useState`, `useEffect` and `useMemo`. Demo state is stored in browser localStorage under `engineering-platform-demo-v1`. The state contains activity, incidents, deployments, alerts, run counters and notes. The UI uses local deterministic data; there is no live backend adapter for these workspace actions. `runAction` applies a short simulated delay, increments counters/activity, and updates some product-specific demo counters.

Shared console functionality present in source:
- Overview metrics, operational pulse SVG sparkline, environment rows, activity stream and product shortcuts.
- Product catalogue rendering/search/category filter function exists in the shared component but lacks its intended static route.
- Nine product workspaces with contextual metrics, sample tables, capabilities and quick actions.
- IaC provider selector (Azure/AWS/GCP), LLM prompt draft textarea, Monitoring log filter.
- Sidebar/topbar, Deployments/Workflows/Activity/Integrations/Settings sections, command palette, notifications, project/environment selectors and theme toggle.
- CSS entrance motion, focus-visible styles, responsive breakpoints and reduced-motion support.
- No evidence of a full error boundary/loading skeleton suite; inspect and add intentionally.
- Sparkline graphics are SVG and sample-only, not a live charting integration.

## Backend and integration architecture

The API is a small modular minimal-API host. `Program.cs` registers ProblemDetails, catalogue query service, package inspector, PostgreSQL DbContext when configured, liveness/readiness checks, and maps Catalogue, Product Factory template validation, DevOps pipeline-plan validation and IaC plan validation endpoints.

Confirmed routes:
- `GET /health/live`
- `GET /health/ready`
- `GET /`
- `GET /api/catalogue/products?category=...`
- `GET /api/catalogue/products/{slug}`
- `POST /api/product-factory/templates/validate`
- `POST /api/devops/pipelines/validate`
- `POST /api/iac/plans/validate`

The storefront calls the Catalogue API via `PLATFORM_API_URL` (Compose uses `http://api:8080`). The engineering console is intentionally disconnected from API product actions and uses local browser state. Do not describe these as integrated live APIs.

PostgreSQL migrations currently include initial platform schemas and catalogue/product registry. Product Factory demo seed builds a sample ZIP, manifest and SHA-256, then inserts published catalogue metadata. The package inspector applies archive safety checks, hash verification and resource bounds. The deterministic worker is a separate executable.

## Product-by-product status

Status vocabulary: **Implemented** = verified source exists; **Partial** = limited slice only; **Mocked** = demo-only UI/sample data; **Planned** = documented backlog; **Not started** = no runtime implementation evidenced.

| Product | Frontend | Backend/API | Demo interactions | Tests / remaining |
|---|---|---|---|---|
| MLOps | Mocked workspace, sample model registry rows/metrics/capabilities | Not started for MLOps domain | Simulated training/evaluation action, local activity | Shared Playwright route test only; add model lifecycle, experiments, registry and deployment APIs |
| AIOps | Mocked incident workspace, severity/status sample rows | Not started for AIOps domain | Simulated incident action adjusts local incident count | Shared route test only; add event ingestion, correlation, RCA/remediation workflows |
| DBOps | Mocked database inventory/health/capacity rows | Not started for DBOps domain | Generic local demo actions | Shared route test only; add safe DB inventory/query/backup/restore/capacity contracts |
| LLMOps | Mocked provider/cost rows and local prompt draft textarea | Not started for LLMOps domain | Local prompt draft and simulated evaluation; no provider call | Shared route test only; add provider abstraction, prompt registry, eval and cost APIs |
| DevOps | Mocked pipeline runs/history and capability controls | Partial: pipeline-plan validation endpoint and validator; no pipeline execution adapter | Simulated pipeline/release action | API validator tests + shared route test; add workflow execution/status integration |
| ArgoCD | Mocked application sync/health rows | Not started for ArgoCD integration | Simulated sync/rollback-style actions | Shared route test only; no ArgoCD API connection |
| Helm | Mocked chart/release rows | Not started for Helm execution | Simulated release actions | Shared route test only; no Helm CLI/cluster execution |
| Monitoring | Mocked service/SLO table, local log filtering | Partial shared health endpoints only; no telemetry query API | Filter local sample logs, simulated alert action | Shared route test only; no live metrics/logs/traces/alert provider |
| Infrastructure as Code | Mocked provider selector and sample plan inventory | Partial: IaC plan validator; Terraform baseline modules for Azure/AWS/GCP | Provider selection and simulated validation/plan action; no apply | Validator tests and Terraform CI; no real provider plan/apply, drift or backend provisioning |

### Shared Product Factory (cross-cutting)
- Implemented: versioned product manifest/template schemas and validation; archive inspection; deterministic ZIP worker; SHA-256/sidecar manifest; demo seed.
- Partial: catalogue records/read-only listing and detail.
- Not implemented: general build orchestration, tenant-scoped publishing workflow, sandbox isolation, quarantine/approval, artifact storage, SBOM/provenance signing, entitlement-controlled downloads.

## CI and verification evidence at audit

Latest relevant runs on audited develop HEAD `d95210a7...`:
- [Frontend demo validation #42229449085](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42229449085): **failed**. Typecheck passed; production build passed; Playwright ran 6 tests, 4 passed and 2 failed.
  - Failure 1: command-palette test waits for a button named Infrastructure as Code that is not found in the actual palette.
  - Failure 2: product search test cannot find the search textbox because `/console/products` has no static page route.
- [API and PostgreSQL validation #42229449151](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42229449151): overall **failed** because integrated Compose demo smoke job failed. API/PostgreSQL migration/API test job passed; reusable worker build/validate passed.
  - Compose stack built and started; migration/seed logs show both migrations applied and sample catalogue package seeded.
  - The demo smoke step failed; logs include a PostgreSQL `__EFMigrationsHistory` relation-not-found error during startup/health activity. Root cause is not yet established. Inspect full logs and migration/connection lifecycle before changing migrations.
- Historical cancelled workflow runs are not evidence of success.
- No local build, local browser run or running localhost service was available to this GitHub-only audit.
- The repository API cannot reveal local dirty/untracked files or local running processes.

## Configuration and local development

- Copy `.env.example` to `.env` using `make setup`; replace the placeholder password locally. Never commit `.env`.
- Root Compose starts PostgreSQL 16. Demo Compose starts migrations, API, Product Factory seeding and Next.js storefront.
- Frontend local dev can use `PLATFORM_API_URL=http://localhost:8080` and `npm install && npm run dev` from `apps/web`.
- Full steps and caveats are in `DEMO_GUIDE.md`.

## Security and operational boundaries

OIDC/RBAC/tenant isolation are documented as a blueprint, not implemented runtime behavior. API has no customer identity or protected tenant-scoped write API. No production secrets or cloud credentials belong in the repository. Terraform modules have not been applied to cloud accounts. Payment, downloads, production cloud deploys and external product integrations require later implementation and explicit approvals.

## Continuation rule

Read `PROJECT_STATUS.md`, `NEXT_STEPS.md`, `TECHNICAL_DECISIONS.md`, `DEMO_GUIDE.md`, `AGENTS.md` and `DECISIONS.md`. Then inspect `git status --short`, current refs, latest CI and the exact route/component/test files. Continue with the missing static product index route and failing Playwright selectors; do not start new product/backend scope until the frontend demo gate is green.


## Historical handover snapshot — 2026-11-06 (superseded by current verification below)

The earlier sections describe the initial develop baseline and should be read as historical audit notes. Current remote state has eight branches: `main`, `develop`, five feature branches, and `fix/demo-stabilization`. Open PRs are #4, #5, #6 and #9; PR #8 is closed. PR #9 has not been merged.

The stabilization branch includes the static `/console/products` page, route parsing correction, command-palette accessibility/search improvements, Playwright script normalization, expanded Compose smoke tests, TCP PostgreSQL healthcheck, and detailed failure diagnostics.

### Latest verification evidence

- Frontend run `42232693229` passed typecheck, production build and Playwright on PR #9 commit `ed55f95a3adb532efcd2cceb480585d2591d0115`.
- Integrated run `42235332198`: API/PostgreSQL job passed, worker build/test passed, Compose smoke failed. The API readiness and seeded catalogue HTTP request passed. Homepage server rendering returned the catalogue-disconnected state despite the API returning the sample record.
- API logs contain a `libgssapi_krb5.so.2` native-library warning; the catalogue SQL still executed successfully. PostgreSQL diagnostics found `__EFMigrationsHistory` in `public`. The earlier missing-history-table log is not established as the homepage root cause.
- PR #9 commit `8b8f38e11bd62e52989fe8b34a715d429305a98b` adds a direct Node fetch from the web container and surfaces storefront fetch exceptions. Runs `42236705796` and `42236706292` were pending at last query.
- No local checkout, browser, screenshot capture, npm, dotnet, or Docker Compose execution was available. The container environment could not resolve github.com for `git ls-remote`; GitHub connector reads/updates were used instead.

### Actual demo capability boundaries

The storefront is a read-only catalogue. The portfolio page describes engineering modules. Customer/product detail/cart/checkout/order/download journeys are not implemented. Nine workspace screens and platform sections are browser-local sample/demo experiences. The Product Factory has manifest/archive inspection and deterministic ZIP packaging/seed foundations, not a complete user-facing orchestration/publishing console. DevOps/IaC have plan-validation foundations, not live execution or cloud apply.

### Safe next action

Read the latest workflow results for PR #9 head `8b8f38e11bd62e52989fe8b34a715d429305a98b`. If the in-web-container Node fetch fails, fix Docker networking or runtime API URL. If it succeeds, use the logged server-side fetch exception to correct Next.js standalone runtime configuration. Keep the homepage seeded-product smoke assertion. Do not merge PR #9 until the frontend and integrated workflows pass on the same latest head; do not merge PR #6 or delete branches.

## Current verification — 2026-11-06

Supersedes the earlier pending status above. PR #9 was merged into `develop` with merge commit `09c66d414d0430f142f53d7e19083f7c1b788d87`; its verified source head was `22bb405387e16d1d6fc1694334dd0fc82e80a34b`.

- The storefront-to-API failure was ASP.NET host filtering: `AllowedHosts` omitted the Compose service name `api`. Adding `api` fixed the exact HTTP 400. On that head, frontend/Playwright run [42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484) passed; integrated API, migrations, Compose smoke, and worker build/tests passed in [42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418). Duplicate run [42244051266](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244051266) passed as well.
- Web-container fetch returned the seeded catalogue with HTTP 200; server-rendered home included “Sample Cloud Foundation”.
- Local npm typecheck/build passed and audit is clean (PostCSS 8.5.23 override plus lockfile). Local browser inspection covered the console, catalogue, IaC action and all nine workspace routes. The local homepage shows the API-disconnected state because Docker is absent; local Playwright and backend commands were blocked by missing Chromium and .NET 10, respectively.
- Catalogue/Product Factory implementation is already present on `develop` from `8e23c0b`; PRs #4/#5 are now closed as superseded, with branches intact. PR #8 remains merged into the ingestion feature branch. See the release handover below for PR #6's current state.
- The connector returned no separate push-check summary for post-merge commit `09c66d4`; the successful PR-head workflow runs above are the available CI evidence.

## Branch reconciliation and release handover — 2026-11-06

PR #4 and #5 are closed as superseded, with their branches preserved. `main` is now an ancestor of `develop` through merge commit `9ad2fb93d9d290df74ade0d0a9b04cf6990f6001`; the resulting tree is unchanged. PR #6 is open, mergeable, and draft with title `release: promote validated develop to main`. API/PostgreSQL, worker, Compose smoke, Terraform, PowerShell, and frontend typecheck/build passed on that head. Playwright was still waiting for Chromium installation, and reviewer approval remains outstanding. Do not mark PR #6 ready or merge it until both gates are complete.
