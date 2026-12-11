# Implementation Status

## Production preflight on 2026-12-12

GitHub rejected job-level `runner.temp` on protected main `1b46f112` (run 48886294844, zero jobs). The repair initializes registry credentials in a job step, validates the current publication for AKS, and renders a valid ACME ClusterIssuer. The 53 deployment, safety and certificate checks passed locally. Backend-free validation with Terraform 1.11.4 passed. The official F5 chart 2.9.1 and cert-manager chart v1.21.3 rendered locally.

Live inventory found the existing Central India VNet, Basic ACR, artifact storage, vaults and identities. No cluster, PostgreSQL server or ingress IP was listed. Both approved DNS names returned NXDOMAIN. The local identity was denied access to the foundation state blob, and no plan or deployment was run. The production Entra federation matched the expected repository and environment. GitHub production restricts deployments to main and currently has no required reviewer.

## AKS public ingress implementation — 2026-12-12

The launch branch adds a single public application ingress path to the existing `e5179f4` AKS implementation: the AKS API remains private; Terraform declares one static Standard IPv4 in the existing deployment resource group and grants the AKS control-plane identity `Network Contributor` only on that IP; one F5 NGINX Ingress Controller backs the two-host marketplace Ingress; app and ClamAV Services are explicitly `ClusterIP`. Production-only Helm values route the approved storefront/API hosts, issue/renew TLS through cert-manager HTTP-01, redirect HTTP with 308, apply HSTS and security headers, cap requests at 110 MiB, and set 10/180-second proxy timeouts plus a five-minute Azure TCP idle timeout. The guarded `install-aks-ingress` operation verifies the API is private, checks for any other public LoadBalancer Service, uses the expected static IP, and checks that only the controller service exposes ports 80/443.

Verification: all 39 `tools.tests.test_azure_deployment` tests passed; all 7 infrastructure safety tests and 4 certificate checker tests passed; marketplace Helm lint and production chart render passed; YAML parsing, Bash syntax, and `git diff --check` passed. These are local code checks. Terraform CLI is not installed in this environment, and shell DNS cannot resolve the upstream F5 Helm repository, so the Terraform schema/plan and actual upstream controller-chart render are unverified. The previously recorded Azure inventory found no AKS cluster, so private Kubernetes API connectivity, live IP/LB allocation, DuckDNS, ACME issuance, TLS, and public routing have not been tested here. No Azure, state, Kubernetes, DNS, Actions, or production deployment operation occurred. See [AKS_INGRESS.md](infrastructure/terraform/azure/AKS_INGRESS.md) for the architecture, gates, and rollback steps.

## Launch baseline before consolidation — 2026-12-12

At the start of consolidation, protected `main` was `758f7898f997d136cfc2eadf617cc64ec17ce49b`; PR #57 had merged the sandbox payment, configurable OIDC, ClamAV, and existing-runner deployment work. The current `codex/hosted-build-and-smoke` branch is based on that commit and includes hosted Ubuntu build/ACR publishing, private-release runner configuration, and the ingress implementation above. The final contents must land through the normal protected-main PR process before production use.

The last recorded read-only Azure inventory found no AKS cluster or PostgreSQL server. Previously verified Blob versioning and 30-day Blob/container soft-delete protection remain resolved. Approved hostnames are `engineering-products.duckdns.org` and `api-engineering-products.duckdns.org`; DNS cutover and production operations remain unverified. The local ingress checks below do not prove live private connectivity, IP allocation, DNS, TLS, or public routing.

## Configurable production OIDC — 2026-12-11

The API now has an opt-in generic OpenID Connect authorization-code flow with PKCE, fixed HTTPS callback configuration, issuer and audience validation, state/nonce handling from the OIDC middleware, and a short-lived protected external cookie. Account provisioning requires a verified email and stable issuer/subject; it does not link an existing local account by email. The callback issues the existing short-lived local JWT session cookie and clears the temporary cookie. The identity endpoints retain backend authorization and local return paths are validated. Configuration and IdP registration requirements are documented in `docs/security/IDENTITY_OIDC_RBAC.md`; no provider or tenant was selected and no secrets are committed.

Settings and callback tests now cover session issuance from an authenticated temporary identity, secure session-cookie attributes, open-redirect rejection, malformed/expired temporary cookies, and the disabled route. API build/test execution remains unverified because this clean worktree lacks restored NuGet assets and the available .NET 11 SDK cannot target the repository's .NET 10 projects. No real IdP token-signature/callback exchange or production session lifecycle has been exercised. Provider-specific logout, recovery, MFA, session revocation, and the owner-supplied IdP registration remain follow-up work.

## Marketplace acceptance status — 2026-12-11

The existing automated browser flows cover storefront and console navigation, private routes, simulated product discovery and access controls. `npx playwright test` completed with 19 passed and the one offline-API case skipped by its default condition; that case then passed separately with `PLAYWRIGHT_OFFLINE_API=1`. These browser runs use the test API fixture and are not buyer/seller production integration evidence. The API suite still cannot restore dependencies: NuGet package downloads time out in this environment. No Actions run was started. Real Stripe sandbox, application/API E2E, ClamAV deployment, buyer/seller HTTPS acceptance, and production authorization remain outstanding.

## Sandbox payment protocol coverage — 2026-12-11

The existing Stripe Checkout integration remains test-mode-only and already validates signed webhooks, event idempotency, async checkout results, refund reconciliation, entitlement changes, and the 1% listing / 5% platform fee defaults. This change adds focused regression coverage for integer minor-unit half-up fee rounding, invalid fee inputs, rejection of correctly signed live-mode webhook events, and the five-minute signature window. `docs/commerce/SANDBOX_PAYMENT_OPERATIONS.md` records safe test-mode setup and external provider onboarding requirements; `README.md` now distinguishes the working test-mode path from live commerce and production launch readiness.

Verification is pending: the host has .NET SDK 11, while the project targets .NET 10. `dotnet test --no-restore` could not run because this clean worktree has no NuGet assets. Restore attempts stalled before emitting package progress; a direct HTTPS HEAD to `api.nuget.org` succeeded, but no test result is claimed. No live payment credentials or provider activation were added. Run `dotnet test services/api/EngineeringProducts.Api.Tests/EngineeringProducts.Api.Tests.csproj --filter FullyQualifiedName~SandboxPaymentProtocolTests` after dependency restore in CI or a .NET 10 environment.

## Production launch checkpoints

The [post-repair import plan](https://github.com/infinitystackk/engineering-products-platform/actions/runs/47953742179) passed OIDC. It no longer showed an artifact-storage update or a mapping mismatch. Eight refresh differences still caused rejection. The separate, earlier full refresh had also observed the private-endpoints subnet and one output change. Neither operation persisted state. The read-only review now distinguishes null/empty collection differences from substantive or unknown changes and fingerprints the observed drift and output changes against the reviewed snapshot and source commit. The import gate is unchanged.

The existing protected-main recovery runner `engineering-products-mac` is offline. The Mac's remaining on-disk registration points to the legacy repository, and cannot be used for the active repository until the same runner is re-registered. The AKS workflows have been prepared to target that Mac; no separate Linux runner is part of the launch. The AKS release checks both ingress hostnames and certificate lifetime separately before Helm deployment. Its existing DNS-01 certificate provisioning and approval path remains separate.

## Production launch recovery

Read-only refresh run [47951910931](https://github.com/infinitystackk/engineering-products-platform/actions/runs/47951910931) completed under OIDC without state writes. The restricted backup matches the reviewed serial-4 SHA-256. Live ARM confirms artifact storage versioning and both 30-day soft-delete settings; anonymous access, cross-tenant replication and public network access remain disabled. A fresh guarded import plan is still required.

The two Key Vault ACL changes are consistent with null-to-empty rule lists, with the live vaults still denying public access and configured with no bypass. The three DNS tag changes are consistent with null-to-empty metadata, since the live zones have no tags. The three subnet changes are consistent with empty endpoint-policy lists and empty service endpoints on apps and private endpoints; the database retains Microsoft.Storage. The VNet itself now reports the three independently managed subnet memberships where its saved inline subnet list was empty. That last structural difference needs explicit dependency review before any state persistence. The prior logs showed top-level attribute names only, so exact provider normalization for all nine entries is still provisional. The backup contains no outputs, and database_fqdn is the sole declared foundation output. The next refresh review reports output actions and presence without disclosing values.

The eleven-import gate remains intact. State refresh persistence, fresh import review, AKS and PostgreSQL provisioning, runner registration, production database migration, image publication, DNS and payments remain separately controlled. Use the last verified ZIP without rebuilding it.

## Foundation recovery evidence

Run 46933977032 rejected updates across eleven distinct resource addresses. Its historic logs give addresses and actions but lack attribute names, so they do not justify changing live configuration or the reviewed mapping. The import guard now reports sanitized resource drift and import address mismatches even when the same plan also changes outputs or reports deferred changes. All 29 Azure deployment contract tests passed. The exact-snapshot, eleven-import and zero-mutation gates still apply.

## Azure Infrastructure Automation 1.0.1 — release candidate

The release candidate adds an optional Azure Monitor availability alert for private artifact storage, independently verifies the GitHub apply reviewer, separates Azure DevOps pull-request validation from the private deployment pool, and requires a normal zero-change plan after apply. The archived package passed fresh-extraction checks for 75 hashes, six offline Terraform root validations, 13 mocked Terraform tests, nine Python tests and the high/critical Trivy policy. Isolated Chromium and ClamAV verified independent review, rejection of changed bytes, publication, simulated purchase and exact-byte download of 1.0.1. Sandbox runtime acceptance is still required for hosted federation, scoped Azure access, logging and alert delivery, private traffic, and database restore.

## Azure Infrastructure Automation package — local acceptance

The Azure-only 1.0.0 candidate adds a private backend bootstrap and five Terraform stacks for foundation, App Service, AKS, managed databases and messaging. GitHub Actions and Azure DevOps examples use federated identities and separate reviewed plan and apply stages. The reproducible archive includes a manifest, checksums and a CycloneDX SBOM. Existing engineering product packages are unchanged.

Fresh-extraction validation passed for six Terraform roots, 11 mocked Terraform tests and three Python deployment-guard tests. The extracted configuration had zero unexcepted high/critical Trivy findings, with two documented private-storage network bypass exceptions. Isolated Chromium and ClamAV acceptance verified submission, rejection, independent approval, denial of changed artifact bytes, publication, simulated purchase and exact SHA-256 download of the candidate. No live Azure provisioning or hosted pipeline execution was verified.

## Master mission and current work — 2026-11-07

The active objective is full platform implementation plus a verified local running application, tracked in [MASTER_IMPLEMENTATION_CHECKLIST.md](docs/MASTER_IMPLEMENTATION_CHECKLIST.md). This is a multi-milestone effort; this file and `NEXT_TASK.md` are continuation state, not completion evidence.

## Identity foundation — implemented on draft PR #10

Adds PostgreSQL tenants, users and security audit events; ASP.NET password hashing; 15-minute signed JWT sessions in HttpOnly SameSite=Strict cookies; authentication and tenant-admin policy; per-IP auth rate limiting; Development-only password registration/login; a same-origin Next.js account page; and identity API/browser tests. Production password endpoints return 503 until an OIDC provider is implemented, and production startup requires a configured signing key. The identity API/browser tests passed; the CI local-stack container now explicitly selects Development. Local API/Compose tests remain unavailable because this host has .NET 8 and no Docker. OIDC/SSO, recovery, email verification, MFA, invitations, revocation and tenant switching remain incomplete.

## Tenant workspace API — implemented on draft PR #10

Adds project and environment list/detail/create/update/archive endpoints with PostgreSQL persistence, validated slugs/tiers, session-derived tenant scoping, cross-tenant 404 behavior and audit events. Migration, all 74 API tests, API image, endpoint smoke and integrated Compose smoke passed in run [42289581701](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42289581701); Terraform module validation passed. The frontend end-to-end run is still in progress. The console has not yet been connected to persisted projects/environments. Local API/Compose tests remain unavailable because this host has .NET 8 and no Docker.

## IaC factory vertical slice — implemented on draft PR #10

Feature branch `codex/multicloud-infra-factory` adds API-backed Azure/AWS/GCP capability data, network-baseline-only package generation, input/private-CIDR validation, a ZIP download and generated-file preview in the IaC workspace. PR #10 CI passed: API/PostgreSQL/Compose, worker, checked-in Terraform modules and all 7 Playwright tests. Generated-code CLI validation and plan/apply/approval execution, state bootstrap, cost, inventory and drift remain unavailable. See [Infrastructure Factory scope](infrastructure/terraform/INFRASTRUCTURE_FACTORY.md). PR #10 remains draft; no production deployment occurred.

Follow-up commit `5bdfd603ea79a91fed70891a3c96619f5119e570` accepts aligned subnets whose ranges include either boundary of the configured network and adds regression cases. `git diff --check` passed. CI passed on the subsequent documentation head `c5b1bb008809a38760f086e672d110426a8e9635`: frontend/typecheck/build/Playwright [42282304650](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42282304650), API/PostgreSQL/tests/container/endpoint and integrated Compose smoke [42282304633](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42282304633), and Terraform validation [42282304504](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42282304504). The API tests could not run locally because this host has .NET SDK 8.0.129 while the project targets .NET 10.

Last updated: 2026-11-26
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
- [x] Searchable engineering portfolio page for product discovery; AI & Data is represented as one product with four solution domains.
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
- Complete product workflows for AI & Data (one verified offline AIOps CLI candidate exists; other domains and operational integrations remain incomplete), DBOps, ArgoCD, Helm, Monitoring and IaC; portfolio cards are not proof of workflows. DevOps and IaC have limited plan-validation slices but no pipeline execution, infrastructure plan generation or provider apply adapters.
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

## Final platform re-audit — 2026-11-25

The Development-only demo seed now publishes `Sample Cloud Foundation` 1.0.0 in the local disposable test catalogue. Its five-file documentation ZIP was built and verified against manifest SHA-256 `408ccf82de5fd113aa6e9f17fa167abcf5e57284017931a39da2c93021eed11`. Eight existing API-test fixture listings were unpublished in that local test database without deleting records; catalogue integration tests now clean their own generated rows in `finally` blocks. The About page now documents the actual Product Factory workflow and explicitly labels unavailable gates. Storefront README claims were corrected.

Verified in this turn: API build (0 warnings/errors); PostgreSQL API test suite 79/79; frontend TypeScript check and optimized build; issue-triage tests 4/4; API readiness; browser rendering/search/filter/detail and local Development registration; public GitHub research persisted 10 leads, and deterministic one-repository validation stayed at Low confidence / Researching. See `NEXT_TASK.md` for details.

The platform is still not a complete marketplace or production-ready release. There is no customer checkout/order/entitlement/download path, owner product CRUD, reviewer decision/publication flow, production OIDC, full admin, or production AI orchestration/scheduling/token governance. The sample cloud foundation is documentation-only. The local Codex browser demo is at `http://localhost:3000`; no commit, push or deployment occurred.

## Local simulated commerce verification — 2026-11-25

This section supersedes the commerce status in the earlier re-audit above. A Development-only purchase/history/detail/entitled-download slice is now implemented. Purchases are explicitly `simulation-only`; no payment method or money is involved. Production purchase and download endpoints fail closed. The local sample release artifact is verified by SHA-256 before entitlement and download. The additive commerce migration is applied to the disposable `engineering_products_test` database, and EF reports no pending model changes.

Verified after implementation: API suite 81/81; frontend lint and optimized build; Product Factory template tests 4/4; idempotent worker reseed; live Codex browser catalogue/search/detail, account login, simulated purchase, purchase history and authorized ZIP download. The ZIP hash matched the published manifest and archive integrity passed. `git diff --check` passed at final review. The Product Factory remains a research-to-private-draft slice without AI, approval decisions or publication. Owner product CRUD, reviewer publication, production payments/identity, secure production ingestion/quarantine/scanning, complete administration and the other engineering product workflows are still missing. Overall status remains **partial and not production-ready**. No commit, push or deployment occurred.

## Five local engineering product packages and shared presentation — 2026-11-25

- Added four independent standard-library CLIs alongside the existing issue-triage CLI: Credential Tripwire, Image Baseline Guard, Service Readiness Probe, and Environment Contract Auditor. Product scope, evidence sources, alternatives, and limits are documented in `products/DELIVERY_CATALOG.md`; the cited primary guidance supports engineering rationale, not market-demand claims.
- Each candidate includes an entry point, tests, example inputs, MIT license, version/changelog, installation/usage/configuration/troubleshooting/security documentation, marketplace metadata, and original accessible SVG preview. `recommended_price` is `$5 USD` and deliberately inactive. `tested-candidate-unpublished` is the recorded status because marketplace product CRUD and approval/publication are not implemented.
- `products/package_delivery.py` creates deterministic ZIPs under ignored `artifacts/delivery-products/`, verifies ZIP integrity and safe member paths, extracts each package to a temporary directory, runs all tests, invokes the principal CLI behavior, checks manifest/preview/entrypoint/docs, and scans the extracted product with Credential Tripwire. The readiness product contacts only an ephemeral loopback server during verification.
- Final run: all five extracted products passed; **16/16 product unit tests** (4 existing issue-triage, plus 3 for each new CLI); all five functional smoke checks passed; no archive-integrity/path issues or credential findings/skips. SHA-256 values are in `artifacts/delivery-products/SHA256SUMS`. Packages are independent and directly runnable with Python 3.9+; there is no pip-install step or third-party dependency.
- Added shared platform brand tokens, keyboard focus styling, cyan engineering-console accents, an original cloud-foundation architecture preview, and a reusable `MarketplaceProductCard` / `ProductVisual` used by the home and catalogue pages. This is a design-system foundation and product-presentation improvement, not a full redesign of every account, workspace and admin route.
- Frontend `npm run lint`, optimized `npm run build`, and API/PostgreSQL suite (81/81) passed after the changes. API readiness returned `Healthy`. The Development app at `http://localhost:3000` was reviewed in the Codex browser. No product was publicly published, and no commit, push, payment or deployment occurred.
- Verification correction: the optimized `next build` itself passes, but `next start` and the emitted standalone server fail on this host with missing generated server chunk modules (`./611.js` / `./vendor-chunks/next.js`). I restored the confirmed `next dev` server on port 3000; only the Development app is currently live. The Playwright suite could not start its 12 cases because the Chromium binary is absent. Chromium downloaded to `/tmp`, but its extraction stalled and was stopped; the tests did not execute. The real Codex browser is used for manual route verification.
- Still incomplete: a backend marketplace record and product-owner workflow for these five candidates, approval decisions/publication, real product galleries and version/change data API, production commerce and identity, full all-route visual/responsive audit, full administrative management, and complete AI Product Factory orchestration/cost governance. The five ZIPs are tested local deliverables, not currently visible catalogue listings or owner-approved customer releases.

## Product Factory local vertical slice — 2026-11-25

- Added tenant-scoped Product Factory problem, evidence, execution, solution and draft records with an additive PostgreSQL migration. The migration was generated through EF's migration SQL generator and applied to the local disposable `engineering_products_test` database; existing migration history and schemas were left intact.
- Added bounded public GitHub Issues Search research, evidence URLs and timestamps, normalized-title grouping, explicit low/medium/high confidence rules, and operator-entered 8-factor scoring. Search content is stored as untrusted data and is never executed. Result counts are not treated as demand estimates.
- Added a signed tenant-admin console at `/console/product-factory`; the same-origin API proxy forwards the existing session cookie. Dashboard metrics, evidence, executions and drafts are persisted records. Manual solution proposals are explicitly marked human-authored and can be loaded again from the API.
- Added a fixed-template build for the repository-owned `issue-triage-cli`: copy allowlist, cleared environment, no shell, fixed Python unit-test command and 30-second limit, deterministic-timestamp ZIP, existing manifest/archive inspection, SHA-256, private tenant-authorized download and a `$5.00 USD` Draft record. Tenant admins can submit verified drafts to a private audited `PendingApproval` state; there is no approve/reject or publish action. This runner is not an OS sandbox and does not accept arbitrary source. The draft template does not claim to implement the live worker reconciliation described by the observed issue; the UI defaults to no problem association.
- Final verification: API build passed with zero warnings/errors; API suite passed 79/79, including tenant-admin authorization on queue submission; Next.js typecheck and production build passed; template tests passed 4/4; `git diff --check` passed; EF `HasPendingModelChanges()` returned false. The additive migration was generated through EF's SQL generator and applied successfully to the local disposable PostgreSQL database.
- Live local Codex browser demo reached `/console/product-factory`, created a Development-only demo tenant, retrieved 10 actual public GitHub issue records per run (20 problem records persisted), validated an evidence lead as Researching/Low (1 repository), stored operator score 40 and a human-authored proposal, then ran 4 template tests, package inspection and draft creation. Reload showed the persisted opportunity, proposal, execution history and draft. The authenticated private-download route returned HTTP 200. The browser then submitted the draft to the private `PendingApproval` queue after server-side revalidation; an audit event was recorded, and public publishing remained unavailable. The ZIP checksum shown in the browser and verified locally was `31899e3af933ddbccb6bb4e0b9c7b56272ab21342196b0fb60bd08d0a0d87af7`; unzip integrity passed. No AI was used. Security scan was not run, and no public product was published.
- API readiness and the web route both returned HTTP 200; API and web development processes are running locally for the demonstration at `http://127.0.0.1:8080` and `http://localhost:3000`. Browser console logs are not exposed by this CUA surface; the Next server log showed successful dashboard/research/solution/package/download routes and an expected signed-out 401 before demo login. No external deployment, push or production changes occurred.
- AI provider integration, nine actual AI agents, recurring worker/scheduler, alternatives research, generated code, arbitrary product sandboxing, security/dependency scanning, SBOM/provenance, approval decisions, registry publication, payments and public downloads remain unimplemented. See the Product Factory documentation set and [LAUNCH_READINESS.md](LAUNCH_READINESS.md).


## Frontend-first demo milestone (in progress)
- [x] Existing Next.js 15.5.28/React 19/TypeScript storefront and portfolio preserved.
- [x] Shared engineering console and nine route-specific workspaces added under `apps/web`.
- [x] Original overview, product metrics, contextual controls and quick actions (historical demo scope; see truthful status update below).
- [x] Original deterministic demo datasets and localStorage behavior (historical demo scope; this simulated state has since been removed).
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

## Browser verification closeout — 2026-11-25

- Rechecked the Development account after simulated purchase: the authenticated account displayed `Sample Cloud Foundation` v1.0.0, purchase history labelled `Development simulation · no payment collected`, and its authorized release download. The downloaded archive had already been verified against the release SHA-256 and passed ZIP integrity checks.
- Browser route reviewed at closeout: `/account`; the Codex browser rendered the persisted session and purchase history. This was a local demonstration only; it did not collect money or publish a product.
- The local frontend and API processes were no longer listening at ports 3000 and 8080 during the post-browser shell check. Do not describe the site as currently live. The earlier browser flow and test results remain evidence of the completed local verification.
- Repository remained on `main` tracking `origin/main`, two commits ahead, with the existing and current uncommitted work preserved. `git diff --check` passed. No commit, push, deployment, or public product publication occurred.

## Marketplace candidate integration — 2026-11-25

- Added a Development-only Product Factory worker mode, `--verify-delivery-candidates`, that reads the five existing `PRODUCT.json` records and ZIPs, checks each archive SHA-256 against `artifacts/delivery-products/SHA256SUMS`, runs the bounded archive safety inspector, confirms embedded metadata and required docs/preview/entrypoint, and reports each exact package reference. Verification passed for all five 1.0.0 archives.
- Added `--seed-delivery-candidates`, which performs the same verification before a single database transaction, then creates missing global `ProductRecord`, `ProductRelease`, and `CatalogueListing` records at 500 USD cents. New releases are `pending-review`, catalogue listings are unpublished, manifest JSON records the correct `delivery-products/<zip>` package reference and digest, and malware scan status is explicitly `not-configured`. Existing release/listing state is not changed on reruns; mismatching product/release identity fails rather than overwriting.
- Updated the demo Compose wiring to mount the existing delivery artifact directory read-only for the API and worker and invoke the Development-only registration mode after the existing sample seed. Delivery downloads resolve through a separate configured artifact root, leaving the sample artifact root intact. Commerce still requires a published listing and `published` release for purchases/downloads.
- The new verification CLI passed for all five existing packages. API and worker builds passed with zero warnings/errors. Focused package-inspector and manifest-validator tests passed 18/18. The separate extracted-product test/smoke result remains the previous verified 16/16 and 5/5; product source/packages were not rebuilt.
- Registered and queried all five rows in a newly initialized, isolated PostgreSQL 16 database under `/tmp` after applying the repository migrations. The query confirmed version 1.0.0, 500 USD cents, exact package path and digest, release status `pending-review`, and `IsPublished=false` for every listing. The seeder ran a second time successfully without duplicating or changing records. This is a disposable verification database, not the database behind the already-running API on port 8080.
- The temporary API on port 8081 returned `Healthy` and an empty public catalogue for the unpublished candidates. The existing Codex browser app on port 3000 searched `Credential Tripwire` and showed “No published products match these filters”; no browser warning/error logs were captured. The current service on port 8080 still exposes only its pre-existing Sample Cloud Foundation demo record. Port 8080 and its database were not modified.
- The full API/PostgreSQL regression suite passed 81/81 against the isolated migrated database; a post-test query confirmed all five candidate rows remain. Docker Compose and browser UI verification against that temporary database were not run. The candidates remain unapproved/unpublished because reviewer identity/decision workflow and security scan results are absent. Product-owner CRUD/upload, reviewer decision UI/API, platform-admin/user management, payment/OIDC provider integration, and a full Product Factory budget/scheduler remain open.
- No commit, push, deployment, or public publication occurred. Current branch remains `main` tracking `origin/main`, two commits ahead; existing work remains in the dirty working tree.

## Marketplace review workflow follow-up — 2026-11-25

- Added a review-decision table and additive migration, API queue/history and approve/reject/request-changes endpoints, separate publisher authorization, and audit events. Reviewer and publisher access is denied unless user IDs are explicitly configured under `Marketplace:ReviewerUserIds` or `Marketplace:PublisherUserIds`. Approval and publication fail closed unless archive validation, malware scan, test evidence, and artifact SHA-256 verification all pass; publication is a distinct action.
- Added `/console/marketplace/reviews` and a same-origin API proxy. The UI shows metadata, package filename/hash, evidence states, and decision history. It labels missing scan evidence as “Not scanned”; it does not expose an artifact filesystem path.
- Added API integration coverage for anonymous access, blocked approval without configured malware scanning, mandatory rejection reasons, persisted reviewer identity/history, and separate publication permission. Full API/PostgreSQL suite passed 82/82 on a new disposable local database; the review migration applied there. API and worker builds succeeded with 0 warnings/errors; web TypeScript check and optimized build succeeded; all five Python package test suites passed (16/16); `git diff --check` passed.
- No malware scanner is installed/configured. No clean result has been asserted, so the five candidates remain ineligible for approval. Scan execution, quarantine, and scan-result persistence are not implemented.
- Earlier integration work verified the five candidate rows against the local API's configured development database (`engineering_products_test`, localhost:5433), with correct package hashes/paths and unpublished pending-review status. Current shell checks to ports 5433/8080/3000 refused connections. The existing Codex browser tab still displayed the catalogue and confirmed no published products matched Credential Tripwire; navigation to the new reviewer route timed out, so the review UI was not browser-verified. Compose uses a separate named database (`engineering_products` on internal port 5432) and Docker is unavailable, so this turn could not migrate/seed/verify the Compose application database. The isolated test run is not evidence of live application visibility.
- The review UI exists, but reviewer/publisher IDs are empty by default; configure intended accounts and apply the migration to the selected app database before use. Product-owner CRUD/upload, product ownership, and full user/admin management were not implemented. `ProductRecord` has no owner association, so these workflows need reviewed ownership and platform-admin authorization semantics before they can safely be exposed.
- No commit, push, deployment, product publication, or payment activation occurred. Branch remains `main`; existing worktree changes remain present.

## Portfolio implementation continuation — 2026-11-25

Completed one tested marketplace lifecycle unit under the master portfolio assignment:

- Added tenant ownership to products with an additive migration. Existing global/seeded catalogue records retain both owner columns as null; newly created owner products bind tenant and creating user. Tenant admins manage only products in their own tenant; foreign-tenant product detail requests return 404.
- Added owner draft create/update, category/summary/price configuration, bounded ZIP upload, manifest validation, archive inspection, SHA-256 verification, private tenant/product-specific storage, immutable version records, draft submission, and reviewer feedback in the owner listing. Product source is never run. Upload uses the API antiforgery request-token header through the same-origin proxy. Compose mounts uploads separately from read-only sample/delivery artifacts.
- Added `/console/marketplace/products` with create/edit, price, package upload, version submission, and review-feedback view. It labels scanning as not configured. The existing five candidate packages and ZIPs were not rebuilt or overwritten.
- Added portfolio, architecture, integration, security/deployment, testing, operations, and product acceptance documentation. The ten products and DataOps are classified according to repository evidence; dashboards and plan declarations are not described as complete integrations.
- Verification: API + worker project build passed (0 warnings/errors); ownership migration applied to disposable PostgreSQL and EF `HasPendingModelChanges()` was false; full API suite 83/83 passed, including owner upload/submission and tenant isolation; web lint and optimized build passed; five existing Python packages passed 16/16 tests; delivery verifier passed all five existing packages; `git diff --check` passed. The disposable database was stopped after tests.
- Limits: live browser verification of the new owner/reviewer screens and Compose startup remain unavailable. Current runtime DB/API did not receive this migration in this task. No scanner is configured; malware scan/test evidence is absent and approval correctly remains blocked. Screenshots, owner archive/deletion, production object storage, product-admin management, and end-to-end testing remain incomplete.
- The product portfolio remains partial, not production-ready. ArgoCD, Helm, the remaining AI & Data solution domains and multiple AIOps operational functions, plus most Monitoring/DBOps/DevOps/IaC operations, are unimplemented. See `PRODUCT_ACCEPTANCE_REPORT.md` and `NEXT_TASK.md`. No commit, push, deploy, publication, or payment activation occurred.

## Truthful console status — 2026-11-25

- Replaced the simulated console overview/workspaces with live API liveness, readiness, and catalogue checks through a same-origin status route. The route reports response availability and HTTP status, and only reports product count when the API returns an array.
- Removed fabricated environment health, uptime/traffic metrics, activity, deployment/workflow rows, logs, connector state, generated results, and simulated actions. Product pages and catalog now label current implementation scope honestly and link to actual workflows.
- Updated the Compose console smoke assertion to check the truthful overview heading. This is a frontend code change only; no deployment/runtime was changed.
- Verification: frontend typecheck and optimized production build passed; `git diff --check` passed. The Playwright suite was attempted, but its 12 browser cases could not launch because the installed Playwright Chromium executable is absent. No browser result is claimed. Live API/browser behavior remains unverified because the local app endpoints were unavailable in the preceding session.

## AI & Data architecture correction — 2026-11-26

- Consolidated AIOps, MLOps, LLMOps, and DataOps under one AI & Data product manifest and central `/ai-data` catalogue. The public portfolio and console now show one AI & Data product; legacy console routes for AIOps/MLOps/LLMOps redirect to the central catalogue. The catalogue filters versioned solutions by domain, cloud, technology, deployment model, and maturity, using the product's `PRODUCT.json` as its data source.
- Added `engineering-ai-data@1.0.0` with one independently executable AIOps Signal Analyzer candidate. It accepts bounded CSV, detects outliers by median/MAD modified-Z score, correlates anomalies by bounded time windows, and produces low-confidence evidence-linked investigation leads. It never executes remediation and does not claim causal RCA.
- Added package install/use/config/security/troubleshooting docs, architecture diagram, operational runbook, sample input, four tests, package smoke validation, GitHub Actions workflow, and Azure DevOps package pipeline. Product maturity and cloud compatibility are explicit: cloud-neutral exported CSV is supported, native AWS/Azure/GCP adapters are not.
- Verification: AIOps source tests passed 4/4. `products/package_delivery.py` built, extracted, tested, smoke-ran and validated all six candidate packages. The Product Factory worker's no-database candidate verifier accepted all six archives and checksums, including AI & Data (malware scan remains not configured). Frontend typecheck and production build passed. `git diff --check` passed.
- No candidate database row was seeded, no public listing/download was created, and no app/Compose database was migrated. Marketplace download/publication remains gated by the existing private review, configured malware scanner, test evidence, and publication workflow.
- This does **not** complete the requested product. AI & Data is a partial product with one offline AIOps candidate. Multiple AIOps solutions, automated alert adapters, dependency-aware causal analysis, approved controlled remediation, all MLOps/LLMOps/DataOps solution suites, cloud-specific IaC/Helm/workloads, production integration/security operations, and end-to-end marketplace download were not implemented or verified. See the exact continuation in `NEXT_TASK.md`.


## Shared solution package standards — 2026-11-26

- Added the versioned engineering solution metadata schema and a tested validator for solution/domain indexing, required metadata, safe package references, applicability declarations and lifecycle evidence gates.
- Added SPDX 2.3 source-archive SBOM generation, archive/SBOM checksum binding and machine-readable acceptance reports. Delivery packaging now verifies extracted package tests and maintained functional smoke checks before recording `PACKAGE_VALIDATED`; output is configurable and immutable package versions cannot be overwritten with changed bytes. Checksum inventory updates are additive.
- Product Factory's no-database candidate verifier now validates SPDX identity, version, archive digest and sidecar checksum for all six current candidates. AI & Data v1.0.2 is package-validated; the original v1.0.0 archive remains intact.
- Verification: standards tests 9/9; AIOps tests 4/4; six package suites and functional smoke checks passed; worker no-database verifier accepted six candidates; web typecheck/build passed. Worker build succeeded with NU1900 vulnerability-data network warnings. No malware/dependency scan, cloud integration, UI browser run, database registration, approval, publication or production deployment is claimed.
- Historical scope note: this earlier assessment covered manifest/package checks only. The shared-engine extension below adds static IAM/IaC/CI/observability/security checks and scanner/report adapters; its remaining tool and runtime limitations are listed there.


## Reusable engineering acceptance engine — 2026-11-26

- Extended the existing v1 solution validator rather than creating a competing manifest. Added independently tested identity/IAM, IaC, CI/CD, observability, security, archive, malware-adapter and acceptance-report modules plus `acceptance-report.v1.schema.json`.
- Static checks inspect real referenced workflow and IaC files; YAML syntax uses Ruby/Psych when installed, while missing Terraform/Helm/Prometheus tools are explicitly `NOT_VERIFIED`. Static OIDC evidence is distinct from provider authentication. Reports include applicability, severity, evidence, recommendations, tool availability/version, package identity/checksums, and an overall ACCEPTED/PARTIAL/REJECTED decision.
- Delivery verification now uses a fresh virtualenv and bounded subprocess tests/smokes, checks archive roots/types/permissions/CRC/size, generates and verifies SPDX source SBOMs, optionally invokes installed ClamAV and captures NOT_SCANNED/NOT_VERIFIED/PASSED/FAILED, and generates a report for all six existing packages. Product Factory verifies report checksum/identity/no-fail status and the exact SPDX-to-ZIP member hashes. No DB seed/publish is run.
- At the time of this assessment, the root Azure DevOps YAML contained a fake-success deployment step and lacked rollback; one GitHub action was not SHA-pinned. During the later launch-readiness milestone, the placeholder was replaced by an explicit fail-closed step and regression test; no deployment is configured or claimed. The six package reports remain historically `PARTIAL` because malware scanning is unavailable. Multi-Cloud Terraform validation remains unverified because the CLI is unavailable.
- Verification: standards tests 35/35; AIOps tests 4/4; six extracted packages passed their tests/smokes, checksums and SBOM acceptance; Product Factory no-database verifier passed six candidates/reports; worker build succeeded with two NU1900 network warnings; `git diff --check` recorded after final edits.
- Limits: static policy patterns are intentionally conservative, not complete provider policy evaluators. No Terraform/Helm/Prometheus validator, malware scanner, dependency vulnerability scanner, OS/network sandbox, provider auth, remote CI query, runtime deployment, or public marketplace publication was available or performed. See `NEXT_TASK.md` for exact continuation.

## Azure DevOps Pipeline Variable Search — 2026-11-26

- Added `products/devops/ado-variable-search`, a modular PowerShell 7 read-only CLI with organization/project discovery, paginated classic/YAML build definitions and variable-group metadata, exact/regex/case-aware names-only matching, optional configured pipeline YAML inspection, bounded retries, sanitized permission errors, queue status, and JSON/CSV output with completeness counts and exit codes.
- Added Entra bearer token, Azure CLI (including an opt-in Azure Pipelines WIF test step), and protected PAT fallback authentication paths. No credentials or external organization access were used. GitHub Actions and Azure DevOps validation pipelines run PSScriptAnalyzer/Pester, schema checks and targeted private package delivery. Added a DevOps solution domain to the existing v1 manifest schema while preserving the four-domain invariant for Engineering AI & Data.
- Added `/devops` solution catalogue metadata, Product Factory candidate metadata, configuration schema/example, security/authentication guidance, architecture and operational docs. No candidate was registered or published. The Product Factory no-database gate now requires `PACKAGE_VALIDATED` and a passed extracted-package check.
- Local verification: shared standards tests 37/37 passed; config example schema validation passed; source standards report was `PARTIAL` with no static failed checks; three pipeline YAML files parsed with Ruby/Psych; web typecheck and production build passed; `products/package_delivery.py --product ado-variable-search` created/extracted the package, verified archive/SBOM/metadata and emitted acceptance evidence.
- Candidate `ado-variable-search@1.0.3` SHA-256: `2cbb1383323e6ba62e46a841c3a7df2357bdf9fbf807764733f3997a2c572669`. SPDX SBOM and archive member hashes were verified by the shared builder. Acceptance is `PARTIAL` / `PACKAGE_INCOMPLETE`; Pester did not run because `pwsh` is unavailable, malware scanning is `NOT_SCANNED`, and remote CI/authentication remain `NOT_VERIFIED`.
- Product Factory verification could not run: the installed .NET 8 SDK cannot build the worker's .NET 10 target (`NETSDK1045`). This is not a database/seed attempt. No PowerShell lint/test, real-organization test, external workflow, registration, approval, publication, deployment, commit, or push was completed.
- Scope limits: pipeline definition API does not expose soft-deleted definitions; YAML search reads only each YAML pipeline's configured file and does not recursively resolve templates or enumerate every repository path. Classic release pipelines, runtime expansion and Key Vault contents are out of scope. See `NEXT_TASK.md`.

## Azure DevOps Variable Search verification update — 2026-11-26

This update supersedes the earlier v1.0.3 / `PACKAGE_INCOMPLETE` verification snapshot above. The candidate is still private and unpublished.

- Fixed empty REST page handling, safe HTTP/timeout error classification, optional configuration handling, and the test discovery/import behavior. Added exact repository and YAML-path filters, surfaced inaccessible/uninspected resources, and deduplicated matching records. The About section is sourced from solution metadata and visible on `/devops` with an `#about` link; the candidate remains explicitly unpublished.
- PowerShell 7.7.0 / Pester 6.2.0: 18/18 tests passed. PSScriptAnalyzer 1.25.0: three PowerShell files, zero Error/Warning findings. The Pester CSV export emits a non-fatal obsolete `-NoTypeInformation` warning.
- Shared standards suite: 38/38 passed. The two manifest/About schema cases validate normalized temporary copies at `LOCALLY_TESTED`, so a package-validated source manifest does not bypass the required package-evidence gate. The v1.0.7 package was built from extracted content and passed its package tests and smoke check.
- Product Factory worker built with .NET SDK 10.0.404 (0 warnings/errors); its no-database verifier accepted all seven private delivery candidates, including `ado-variable-search@1.0.7`. No database seed or candidate registration ran.
- v1.0.7 ZIP SHA-256: `e9321092795b4e6236409836186e8be508548f94f6ec361043324a9b6ba5827a`; SPDX 2.3 SBOM SHA-256: `9358799a80f7ca68e7d0c110b92a6357d71ab354fe0eafe5a986bab52a2cbc39`. Acceptance is `PARTIAL` / `PACKAGE_VALIDATED` (23 passed, 0 failed, malware `NOT_SCANNED`, external identity and remote CI `NOT_VERIFIED`).
- Frontend lint/typecheck and optimized Next.js build passed. Manual in-app browser inspection showed the About heading, metadata-backed content and anchor on `/devops`. Playwright browser tests could not launch because the configured Chromium binary was unavailable; no E2E or mobile-width pass is claimed.
- The repository remains on `main`, two commits ahead of `origin/main`; prior unrelated modified and untracked files remain in place. `git diff --check` passed after the task's code changes. No commit, push, organization access, registration, publication, deployment, or database mutation occurred.

## Marketplace launch-readiness milestone — 2026-11-26

Product development is frozen pending launch. Audit result is **BLOCKED — not production-ready or live**; no existing package is eligible for publication because the mandatory malware scan has not run. See [LAUNCH_READINESS_REPORT.md](LAUNCH_READINESS_REPORT.md), [LAUNCH_PRODUCT_PORTFOLIO.md](LAUNCH_PRODUCT_PORTFOLIO.md), and [PRODUCTION_DEPLOYMENT_REPORT.md](PRODUCTION_DEPLOYMENT_REPORT.md).

- Audited the five Python delivery candidates, AI & Data/AIOps v1.0.2, Azure DevOps Variable Search v1.0.7, demo-seeded Sample Cloud Foundation, Multi-Cloud Terraform source modules, and roadmap/foundation catalogue cards. Seven delivery ZIPs passed package-only Product Factory verification; none has malware clearance or publication approval. Multi-Cloud source is not a release product.
- Found that public `/devops` and `/ai-data` pages exposed metadata for private candidates. `/devops` now redirects to the published catalogue; `/ai-data` shows the four product domains and release-availability state without candidate names, source paths, versions or artifacts. The DevOps portfolio card no longer links to the private solution. Public product detail still uses the shared About component; manual local browser inspection verified the Sample Cloud Foundation About section.
- Replaced the root Azure pipeline's fake-success deployment placeholder with an explicit `Write-Error` fail-closed gate until a real provider and target are configured. Added regression coverage. Shared standards suite passed 39/39.
- Frontend TypeScript/lint and optimized build passed. Local UI/API checks found one Development-seeded product and healthy local health endpoints. Search, category, currency/price sorting and empty search queries returned expected results. Three filtered API tests passed 3/3 with a dummy connection-string registration and no database access.
- Focused Playwright tests could not launch because `chromium_headless_shell-1194` is absent. npm dependency audit could not reach the registry (`ENOTFOUND`). The current source API and running local API differ: owner/reviewer endpoints exist in source but returned 404 from the running runtime. The full API/database suite, reviewer/owner runtime flows and mobile E2E remain unverified.
- No production host/project exists in the repository. No resource was provisioned, database migrated, artifact registered, package approved/published, or deployment executed. Root branch remains `main`, two commits ahead of `origin/main`; pre-existing dirty files are preserved.

The next milestone action is a hosting/project and operating-boundary decision, plus configuring an approved malware scanner. Until those exist and the release gates pass, continue the product freeze and do not call the marketplace live.

## Marketplace blocker execution follow-up — 2026-11-26

This current-source verification supersedes the immediately preceding launch-freeze bullets that said malware scanning, Chromium, online npm audit, current API runtime, or PostgreSQL integration were unavailable. ClamAV 1.5.5/signature DB 28194 cleanly scanned the exact ZIP and extracted tree for all seven latest candidates; EICAR detection was verified; five package acceptance reports are `ACCEPTED` and AI & Data/ADO remain `PARTIAL` for external pipeline/identity evidence. The Product Factory no-database verifier accepted all seven scan-bound reports without registration or publication.

Verified: .NET 10 API/PostgreSQL tests 83/83; current-source owner/reviewer routes returned 401 signed out and security headers; shared standards tests 41/41; full npm audit zero vulnerabilities; frontend lint and production build; Playwright desktop/mobile 19 passed and the isolated unavailable-API case 1/1. These are local test results only.

**Prior launch decision:** `BLOCKED_BY_TECHNICAL_FAILURE` pending production controls. This hosting statement is superseded by the AWS/GCP free-tier deployment assessment below; Azure is excluded by the current task.


## AWS/GCP free-tier deployment decision — 2026-11-26

Evaluated current official AWS and Google Cloud free-tier terms against the actual .NET/Next.js/PostgreSQL/filesystem-artifact application. GCP Cloud Run compute in Mumbai has free quotas, but Cloud SQL PostgreSQL is not perpetually free and GCS free storage is US-region-only. AWS's current Free plan is time-limited and closes after six months/credit exhaustion unless upgraded. Neon Free (Postgres plus S3-compatible object storage) was evaluated as a separate provider option, and is authorized for evaluation, but remains limited, has no India region/SLA, and adds cross-cloud transfer charges.

No AWS/GCP CLI, Terraform, Docker or provider credentials are present. No provider was selected or provisioned, and no infrastructure/deploy files were generated. The app's current artifact path is local filesystem, so the required durable private object storage needs an adapter first. Status: `BLOCKED_BY_COST_REQUIREMENT`; Neon is authorized but GCP cross-cloud egress is not. No AWS/GCP/Neon CLI credentials or project are configured. See [DEPLOYMENT.md](DEPLOYMENT.md) and [PRODUCTION_DEPLOYMENT_REPORT.md](PRODUCTION_DEPLOYMENT_REPORT.md).


## AWS Mumbai deployment milestone — 2026-11-26

Owner selected AWS `ap-south-1`; the latest instruction accepts the cost scenarios and selects small-launch ($59.19/month including GST planning) as the initial operating model, with $129.26 as the high-usage planning reference. Local implementation includes Amplify managed Next.js hosting, .NET 10 API Gateway/Lambda hosting, RDS IAM token generation, private S3 operations, multi-AZ Secrets Manager access and a dry-run-first S3 migration utility. Status: `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` and `BLOCKED_BY_TECHNICAL_FAILURE`; no AWS CLI/account role is available here, and database bootstrap, production identity, worker execution and deployment/recovery validation remain incomplete. See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md).

Python unit tests for cost calculations and S3 migration pass locally. Terraform is absent; NuGet restore previously failed with `NU1301`/DNS, frontend dependencies are absent, so infrastructure, API and Amplify builds remain unverified. No AWS resources, account upgrades, apply, deployment, commit, or push occurred. Remaining technical blockers include DB migration/user bootstrap, production OIDC, on-demand ClamAV/Product Factory workers, protected deployment/rollback and external account configuration. See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md).

## Azure Terraform and GitHub OIDC deployment implementation — 2026-11-28

- `TERRAFORM_IMPLEMENTED`. Added local-first Entra/bootstrap state, a GitHub-managed Azure foundation, an isolated database migration job, and an image-digest-based web/API release root. Terraform defines Azure infrastructure, private storage and all role assignments, including repository-scoped ACR access. Reviewed Azure workflows gate OIDC login on protected `main`, the exact `production` environment, and a recorded independent approval. The workflows cover validation, plan, apply, verified build/push, migrations, deployment, smoke checks and rollback.
- Verified the four roots with Terraform 1.11.4 and locked providers. All 85 API tests passed against disposable PostgreSQL 16 using the restricted runtime role. The migration login applied ten migrations and reran idempotently. The runtime login could read catalogue data and was denied schema creation. Frontend typecheck and optimized build passed. The standalone build used two runtime API origins and returned 503 for missing and invalid origins. Playwright passed 19 desktop/mobile cases with the loopback API fixture and the isolated missing-origin case passed separately. All 14 tooling tests and actionlint passed. The shared standards suite ran 41 cases with one scanner test skipped.
- The current-source API build required fixes to existing S3 SDK usage and local artifact promotion. The API builds without warnings. Existing AWS and private candidate work remain in the workspace.
- `BOOTSTRAP_REQUIRED` and `BLOCKED_BY_EXTERNAL_APPROVAL`. The Azure subscription, cost, GitHub environment and authorized administrator bootstrap are pending. `OIDC_CONFIGURED`, `READY_FOR_ENVIRONMENT_PROVISIONING` and `READY_FOR_GITHUB_ACTIONS_DEPLOYMENT` are unverified. Docker image execution, live Azure role propagation, state authentication, Key Vault resolution and recovery require the external environment. No commit, push, Azure provisioning or deployment occurred. See the [Azure production runbook](infrastructure/terraform/azure/README.md).

## Azure pre-bootstrap corrections — 2026-11-28

Local `main` now references the existing Azure group, `tfstaterk/tfstate` and Entra principal without creating duplicates. Protected workflows preserve the three existing secret names and authenticate private GitHub API calls. Added claims verification, Central India workload placement, a scoped budget, and audit diagnostics. Four roots validated, actionlint passed, 17 tooling tests and 85 API tests passed, and 20 Playwright cases and local deployable package checks passed. Checkov reported 24 passes and 24 failures. Live Azure ownership, state, quota, remote protection and OIDC remain blocked. See the [verification report](infrastructure/terraform/azure/PRE_BOOTSTRAP_VERIFICATION.md).

## Azure launch implementation — 2026-11-28

Local `main` now targets `tfstaterk/tfstate` with default read-only lookup and an explicit absent-container bootstrap path, keeping bootstrap state local. Central India plans use Basic ACR, Consumption scale-to-zero, private PostgreSQL with explicit subnet NSGs, ZRS artifact storage, audit logs and four actual budget thresholds. Release now gates migration and deployment on SBOM/image scans, identity-bound Cosign verification and an explicit migration review. See the [launch verification report](infrastructure/terraform/azure/LAUNCH_VERIFICATION.md) for tests and open findings. No live Azure plan, state change, provisioning, commit or push occurred.

## Azure infrastructure-only workflow — 2026-11-28

Prepared the dedicated infrastructure dispatch and reversible launch freeze locally. Authenticated GitHub inspection found 12 active registrations, an unprotected main branch, HTTP 404 for production environment lookup and immutable OIDC subjects. Automatic review rejected the workflow-disable request. The freeze is unpublished and no GitHub or Azure mutation or workflow run occurred. See the [infrastructure handoff](infrastructure/terraform/azure/LAUNCH_VERIFICATION.md#infrastructure-only-deployment-handoff--2026-11-28).

The owner explicitly authorized suspension through launch. GitHub confirmed all 12 existing registrations manually disabled and zero queued, waiting, pending, requested or in-progress runs before publication. This does not authorize an Azure apply or application deployment.

After publication GitHub verified all 12 preserved workflows manually disabled and the dedicated infrastructure workflow as the sole active registration. GitHub Free returned 403 for protection and branch rules on this private repository. Production remains absent and live federation and Azure preflight remain blocked. No dispatch occurred.

### GitHub Free dispatch and temporary cleanup

The dedicated workflow now uses branch-bound immutable OIDC, verifies the existing workflow freeze, and binds infrastructure apply and cleanup to reviewed plans. Terraform formatting and all four root validations passed. Workflow lint, shell syntax and four plan-guard tests passed. Checkov reported 32 passes and 26 failures. Live federation and state ownership verification remain blocked. See the [GitHub Free infrastructure dispatch](infrastructure/terraform/azure/LAUNCH_VERIFICATION.md#github-free-infrastructure-dispatch).

### Fresh Azure foundation in West India

The infrastructure workflow supports initial state creation in the existing backend and a reviewed create-only foundation plan. West India is gated on actual subscription provider availability. Vault and artifact storage use private access and artifact diagnostics cover both Blob and Queue services. See the [fresh infrastructure handoff](infrastructure/terraform/azure/LAUNCH_VERIFICATION.md#fresh-west-india-infrastructure).

### Apple Silicon Azure runner integration

The main-only infrastructure workflow targets the verified repository runner and isolates Azure CLI credentials and Terraform working data from the Mac account's default configuration.

Terraform initialization and validation passed for all four roots. The private-endpoint subnet now enforces an NSG, and six plan guards pass. Checkov reported 49 passes and 18 failures with zero skips. The Next.js production build and all 85 API tests passed with temporary PostgreSQL, including two migration runs and a least-privilege runtime-role check.

The first self-hosted run confirmed the Mac architecture and GitHub OIDC claims. Azure Login returned “No subscriptions found”. No backend preflight or infrastructure changes ran. The local npm production audit and NuGet vulnerability audit reported no vulnerable packages from their configured sources.

The failed retry of run 46166333424 was attempt 2 of the original dispatch. The first-attempt safeguard now reports how to start a fresh preflight. The workflow also verifies the selected subscription and checks the Contributor assignee against the authenticated service principal's object ID without logging credentials.

The twelve foundation variables are present, and the database password is stored as a repository secret. The configured IPv4 subnets pass size, containment and non-overlap checks. The PostgreSQL SKU format and monthly budget amount need correction. A fresh preflight confirmed OIDC access, the backend's private container, Blob versioning and both soft-delete protections.

The authenticated regional inventory identified Central India and South India as the common India regions. The foundation and workflow now target Central India. Preflight checks the regional support intersection, registered dependencies, ZRS storage, Container Apps profiles and the configured PostgreSQL SKU.

The local workflow proposal adds a Terraform-free `verify-iam` operation for the foundation. Four focused IAM tests, six plan-safety tests, and workflow lint passed. The operation awaits implementation review before publication or dispatch.

Live IAM run 46241436547 authenticated successfully and stopped at an ambiguous delegation check. The local diagnostic refinement distinguishes direct grant count, principal type, condition version, condition mismatch and unreadable metadata. It awaits review before publication or dispatch.

IAM run 46242006709 confirmed one direct grant with unsupported version 2.0 condition syntax. Local changes add redacted condition evidence to the read-only verifier log. Nine IAM tests, six plan-safety tests, workflow lint and the diff check passed. Live evidence capture awaits approval to publish and dispatch.

The latest live condition is valid. The IAM verifier now distinguishes scoped ARM not-found responses from authorization and API errors and checks inherited and descendant authorization evidence for independently confirmed absent targets. Thirteen IAM tests and six plan-safety tests passed.

### Staged Azure application release

The frozen production workflow now stages image publication, migration plan and Apply, and release plan and Apply in one workflow. Publication records two signed image digests. Migration reuses the API digest. Subsequent stages verify the publication run and signatures, require separately reviewed state and plan fingerprints, and require successful migration for the same candidate before release. The release summary records ready revisions, observed replicas and the same-origin smoke result before recording a rollback tag. The production gate and workflow freeze are intact. No workflow was published or dispatched for this implementation.

All 30 Azure tests passed, including signed-candidate provenance and rejection of changed application state or plans. Workflow lint passed for both the registered definitions and the extracted application workflow. Shell syntax and the diff check passed. The release smoke and replica reporting passed with simulated Azure and HTTP responses. Live image publication, migration, and storefront health remain unverified.

The application workflow checks GitHub branch and environment protections before building images and separately checks the independent deployment approval before Azure login. GitHub returned 403 for private-repository branch protection and 404 for the production environment. The runbook records the required GitHub environment settings. All 30 Azure tests and staged workflow lint passed after this change.

The storefront smoke check now exercises the paginated catalogue search used by the live storefront and requires the rendered catalogue to be ready. It rejects an HTTP 200 fallback page while accepting a healthy empty catalogue. Type checking, the Next.js production build, and both smoke fixtures passed locally.

### Organization application deployment

The application workflow and production OIDC checks now target the organization repository and its immutable owner ID. The deployment contract tests passed. The repository branch is protected. GitHub still shows the application workflow disabled and the production environment without an independent reviewer or an explicit main-only policy. Image publication and live workload health remain unverified.

The one-time publish attempt 46328321739 built the API image and stopped before publication when the storefront Docker context omitted the AI & Data manifest. The Azure and demo builds now use a restricted repository-root context. The consumed activation variable was removed and the marker was retained.

Publication run 46329794780 passed the standing solo guard and built both images. The unconfigured storefront smoke probe was rejected by a connection reset during startup. The probe now retries transport failures while the container is running and still requires HTTP 503. The corrected container smoke check has not run on GitHub.

Publication run 46330364960 built both images and passed the runtime smoke checks. Trivy blocked the web image with ten high-severity Node package findings. The web image now copies the Node executable and standalone application into a matching clean Alpine runtime without package managers. Trivy remains a blocking gate. The final image scan must be verified in a fresh publish run.

The first authorized migration plan initialized the backend and failed during Terraform planning. Failed application plans now report sanitized error categories and safe Terraform addresses. A failed migration review also checks the existing Azure dependencies by ID. The diagnostic does not print provider payloads, change Azure configuration, or apply Terraform.

The ten demo product listings now have reproducible version 1.1.0 read-only tools and package-specific acceptance fixtures. The delivery builder runs tests from fresh extracted ZIPs and records the package SHA-256. Product details display the new metadata only for an exact release digest match. The separate package preview does not modify the currently exposed 1.0.0 demo.

### Engineering product packages v1.2.0

- Added operational CLIs and extracted-package acceptance checks for all ten engineering packages.
- Local acceptance exercised Terraform 1.11.4, Helm 3.19.0, SQLite and artifact integrity. Argo CD and Kubernetes use CLI fixtures. ClamAV signatures were unverified, so the seller tool withheld a clean malware verdict.
- These ZIPs are separate from the running storefront and public preview. Live provider, monitoring, CI and current-signature acceptance remain separate.

### Engineering products operational acceptance

- Rebuilt and executed the v1.2.0 kits from fresh extracts. Added pinned OpenSSL approval and scan evidence, a real local release artifact and execution check, multiclass cohort scoring, a CSV-to-SQLite freshness pipeline and bounded Kubernetes log summaries.
- Terraform 1.11.4 produced a real offline plan using signed HashiCorp AWS provider 6.28.0. Policy accepted one create and rejected the exact same operation with a zero-create limit. No state file was created. Helm 3.19.0 linted and rendered the chart and rejected an unsafe overlay.
- ClamAV 1.5.5 fresh signatures passed daily CVD verification. The extracted seller kit passed the clean ZIP, detected EICAR and withheld a verdict without a verified signature database. Prometheus 3.16.0 fired on high burn after the full hold and kept low burn inactive. Grafana 13.3.2 provisioned the dashboard and returned both recorded series through its signed Prometheus datasource plugin.
- Application-level cluster acceptance remains blocked by the absence of a disposable Kubernetes runtime. Argo CD and Kubernetes diagnostic acceptance stays at the CLI fixture boundary. Authenticated cloud planning and hosted CI remain unverified.

### Infrastructure product candidates

- Added an Azure-specific AKS Terraform starter with an isolated network, private production control plane, scoped identities and role grants, a pinned provider, and four network-checked profiles. AzureRM 4.60.0 validated locally with the backend disabled. Live Azure planning, provisioning, and private cluster integration remain unverified.
- Added immutable saved-plan inspection, a Helm workload with Service, autoscaling and disruption budgets, and an Argo CD gate for failed operations. Only those three changed product packages were rebuilt as v1.3.0 candidates. Other products retain their previously verified v1.2.0 archives.

### Commercial engineering suite v1.4.0

- All ten products received operational changes and fresh versioned packages. New controls include single-use signed approvals, reviewed Terraform resource types, Argo reconciliation age, startup probes, a latency alert, partition row budgets, pinned model input digests, Kubernetes rollout diagnostics and seller member checksums.
- Added guarded plan/apply pipeline templates and Azure OIDC contracts for both CI platforms to the downloadable AKS kit only. Hosted execution, Azure provisioning and private Kubernetes acceptance remain unverified. The public preview has not been changed.
- Verified all ten fresh extracts, embedded checksum manifests, SBOM hashes, bundle checksums, and packaged YAML/shell syntax. The freshly extracted AKS root passed Terraform formatting and AzureRM schema validation with the backend disabled. Prometheus emitted the high-burn alert after 129 seconds, low burn remained inactive, Grafana returned both series, and the real promtool latency scenario passed.

### Engineering solution suite v2.0.0

- Built and tested all ten fresh packages, including content-addressed no-overwrite promotion, signed SBOM-bound dependency policy, PostgreSQL approval consumption, AKS user pools, Argo Application rendering, Helm TLS and NetworkPolicy, SLO routing, data reconciliation, model hashes and read-only node diagnostics.
- Real acceptance covered concurrent approval exclusion on a private PostgreSQL 16 instance, local promotion, one Critical and three High findings from Trivy 0.77.0 for the test dependency, Alertmanager 0.35.1 loopback page and ticket delivery, Prometheus rules, Helm 3.19 rendering, Terraform and pinned AzureRM schema, and ClamAV clean/EICAR tests. OpenSSL signed test records do not constitute a production reviewer or external attestation.
- Live cloud, hosted pipeline, Kubernetes rollout and Argo controller acceptance remain open.

### Engineering solution suite v2.1.0

- Added validated no-overwrite CSV snapshot publication, actual digest-pinned multiclass inference, full declared-PURL scanner coverage, and a scrape-loss alert. Added executable acceptance scripts for AKS workload status, Argo revision checks, Helm failure and rollback, and Kubernetes diagnostic RBAC.
- The local host lacks a disposable Kubernetes runtime. Cluster scripts passed shell syntax and missing-argument rejection. Authenticated Azure services, cluster rollouts, and hosted CI remain external acceptance.

### Engineering solution collection v3.0.0

- Added signed build provenance, safe seller ZIP staging, StatefulSet rollout diagnostics, Argo resource drift detection, snapshot digests and explicit inference semantics. Added an Azure sandbox inventory guard, Helm server-side validation, and Deployment availability rules.
- Fresh package acceptance exercises local Terraform, Helm, promtool, SQLite, numeric inference, OpenSSL, and ClamAV including staging. Release manifests separate local and unexecuted integration results. Live Azure, Kubernetes, Argo CD and hosted pipelines remain unverified in this environment.

### Isolated v3.0.0 marketplace launch acceptance

- Updated the isolated catalogue seeder to require a matching release manifest, accepted inventory and exact ZIP digests. Verified all ten releases against a new PostgreSQL 16 database and loopback .NET 10 API with simulated payments.
- Verified registration, login, catalogue version/digest, order creation/history, byte-exact downloads, duplicate-order and cross-account denial. Verified seller ZIP upload and review submission, traversal rejection, tenant isolation and unpublished-draft visibility. Local API and database were stopped after testing. No production seller publication, browser acceptance, cloud deployment or workflow run was performed.

### Marketplace browser launch acceptance

- Fixed same-origin logout proxy handling for HTTP 204 responses and restored the sign-in view after logout.
- Playwright Chromium passed the ten buyer journeys on isolated Next.js, .NET 10 and PostgreSQL 16. Registration, sign-out/sign-in, catalogue version and digest, simulated checkout, order history, duplicate rejection, authorized downloads and ZIP SHA-256 all passed. API seller submission and tenant isolation passed in the same environment.
- Independent reviewer/publisher browser acceptance, live AKS and stable HTTPS remain open. Production does not expose the Development-only simulated purchase path.

### Hosted marketplace preview gate

- Added opt-in simulated checkout for a dedicated MarketplacePreview deployment with required Azure Blob and PostgreSQL configuration. Production keeps its existing disabled commerce behavior. Helm validates a dedicated preview namespace and renders opt-in settings only.
- Review and publication reject the listing owner and their tenant even if allowlisted. Focused Production and preview endpoint/policy checks passed, and the marketplace review test passed against disposable PostgreSQL including self-review denial. Full independent publication UI acceptance, protected merge, cloud deployment and HTTPS acceptance remain open.

### Isolated preview deployment and publication acceptance

- Prepared a manual-only Azure AKS preview workflow with a dedicated GitHub environment, an exact namespace binding, signed preview image digests, and distinct preflight, deploy and verify operations. No infrastructure changes or migrations were executed.
- Real Next.js browser, .NET API and disposable PostgreSQL acceptance passed for seller submission, independent approval and rejection, self-review denial, pre-approval and rejected publication denial, changed-byte denial, successful publication, and the buyer's SHA-256-verified download. Genuine ClamAV evidence was recorded. Fixed the scanner adapter to accept space-padded single-digit signature dates.
- GitHub returned 404 for the preview environment and listed no eligible repository runner. Preview namespace and service bindings remain unverified.

### ClamAV seller-upload execution path

- Seller ZIP uploads now pass bounded archive inspection and a live ClamD `VERSION` plus `INSTREAM` scan before any private candidate artifact is stored. Clean scan evidence binds pre-scan, post-scan, and inspected SHA-256; it records engine version, signature database timestamp, and scan time. Infection is rejected; missing, stale, malformed, or unavailable scanning fails closed. Transient failures are retried once.
- Production protocol review found that ClamAV closes each non-session command connection; the scanner now uses separate sockets for `VERSION` and `INSTREAM`. A .NET 10 temporary harness compiled the actual `ClamAvScanner.cs` and passed a clean sample plus an in-memory EICAR test string against local ClamAV 1.5.5 with database 28208. Both results had matching before/after hashes and fresh engine evidence; the EICAR sample was not written to disk or uploaded. The harness is temporary and not a repository artifact.
- The marketplace Helm chart adds a digest-pinned ClamAV deployment, private ClusterIP service, API-only ingress NetworkPolicy, 100 MiB stream limit, and memory reservation. Deployment guidance documents signature freshness, fail-closed behavior, CNI enforcement, monitoring, and external rollout prerequisites.
- Helm lint and render passed with immutable test digests; `git diff --check` passed. Full API tests remain blocked because NuGet package downloads through the CDN time out after 100 seconds. Production ClamAV image digest approval, node memory, NetworkPolicy enforcement, deployed scanner smoke test, and seller upload acceptance remain unverified.
