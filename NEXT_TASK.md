# Next Task

## Production execution from PR #58

The deployment workflow in `1b46f112` failed GitHub validation. Review the workflow repair and select the resulting protected-main release SHA. Use the production OIDC identity to read the current backend snapshot and verify the required imports before planning AKS. Supply the successful publication run for that same SHA to image verification, migration and deployment. The independent production approval and migration recovery checks still apply.

## Latest task — consolidate and launch production

The launch branch `codex/hosted-build-and-smoke` starts at protected `main` commit `758f7898f997d136cfc2eadf617cc64ec17ce49b` and contains hosted Ubuntu image publishing, private release runner configuration, and the F5 NGINX + AKS Standard Load Balancer ingress implementation. Consolidate it through the normal protected-main PR path. After verifying the merge, use that resulting `main` as the sole production source, inspect the live Azure state, and proceed with the intended launch operations. Review Terraform plans before Apply; stop only for unexpected destructive/replacement changes, production-data risk, unrelated infrastructure, or material unplanned cost. Keep payment processing in test mode.

Latest local checks: 39 Azure deployment tests, 11 infrastructure safety/certificate tests, marketplace Helm lint/render, and Bash syntax passed. The local workflow YAML parser check needs Ruby/Psych because PyYAML is not installed. Terraform CLI is unavailable and shell DNS cannot resolve GitHub or the F5 Helm repository, so no Terraform plan or upstream chart fetch is verified. Last recorded read-only Azure inventory found no AKS cluster; private connectivity, live IP, DNS/TLS, public routing, and buyer/seller HTTPS acceptance remain unverified. The implementation has not yet been activated in Azure.

## Production launch execution update — 2026-12-11

### Previous execution state before consolidation — 2026-12-12

Protected `origin/main` is `514e3166cffd123f1b698e97085d24d0f1411111`. Continue in the existing `codex/marketplace-production-e2e` worktree; do not create another branch. The local branch contains sandbox payment, OIDC, and ClamAV work that is not present in the protected-main tree, plus uncommitted changes adapting production and AKS workflows to the existing Mac runner. The changes are local and uncommitted. Do not push, open/update a PR, or dispatch workflows until the owner explicitly authorizes the exact operation and its workflow triggers.

Use only `engineering-products-mac`; do not create or provision any additional runner or VM and do not use `azure-aks-private`. The existing Mac registration must be migrated manually to this repository before it can accept jobs. Its current tool inventory lacks Docker/Buildx and a running engine, which blocks image build/test/push/rollback. Azure currently has no AKS cluster, so private AKS and PostgreSQL reachability are not available. Blob protections are already verified and resolved; do not repeat the repair. Approved DuckDNS names are `engineering-products.duckdns.org` and `api-engineering-products.duckdns.org`.

Existing focused browser, ClamAV harness, Terraform validation, and package evidence is recorded in `IMPLEMENTATION_STATUS.md`; reuse it. Full .NET API verification remains blocked by NuGet delivery and a .NET 10 SDK/runtime environment. Do not claim a production launch without a deployed application and external HTTPS buyer/seller acceptance. No GitHub Actions, Terraform/state, migration, infrastructure deployment, DNS, or payment operation has been started.

Local workflow YAML and shell parsing, diff whitespace, Helm chart lint/render, and a stubbed short-lived ACR login helper check passed for the prepared changes. These checks do not prove runner registration, Docker availability, private AKS access, an Azure deployment, or public buyer/seller acceptance.

## Previous execution notes

The following prior notes are historical context; latest constraints and state above take precedence.

The local ClamAV protocol fix and updated execution evidence are currently uncommitted. Focused browser fixture tests and a real local ClamAV daemon harness passed; full .NET API tests remain blocked by NuGet CDN timeouts. Azure Terraform roots validated locally without a backend or state access, while the legacy AWS marketplace root has validation errors. Current exact evidence and limits are recorded in `IMPLEMENTATION_STATUS.md` and `docs/PRODUCTION_LAUNCH_PREREQUISITES.md`.

Next: restore working NuGet package delivery, run the .NET 10 API suite and integrated PostgreSQL-backed seller-to-publication/payment tests, then inspect the full diff and commit the local changes. Do not push/open a PR or trigger Actions until explicit authorization. Production deployment remains blocked on online production runners, confirmed hostnames/DNS, provider OIDC registration, approved infrastructure plans/applies, and separate migration/DNS/payment approvals. Never describe the site as live without external HTTPS acceptance evidence.

## OIDC provider configuration and acceptance

After selecting an identity provider and public API hostname, register the exact HTTPS callback URL from `docs/security/IDENTITY_OIDC_RBAC.md`, then configure `Authentication__Oidc__Authority`, `ClientId`, `ClientSecret`, `RedirectUri`, and `CallbackPath` through the production secret/configuration store. Run the OIDC settings and callback tests in a .NET 10 environment, then perform provider-backed token-validation/sign-in/logout and authorization acceptance. Do not put client secrets in Git or chat. Provider-wide logout, recovery, MFA, and session revocation are not implemented.

## Browser and API acceptance

Restore the Playwright Chromium runtime, then rerun `npm run test:e2e` and the existing isolated seller-publication browser acceptance. Run the full API test project in a .NET 10 environment with its PostgreSQL test service. Capture results for seller upload/scan, independent approval, unauthorized publication/download, sandbox checkout/webhook idempotency, entitlement, and package SHA-256. Do not substitute a live production payment or publish malware fixtures.

## Sandbox payment regression validation

Run `dotnet test services/api/EngineeringProducts.Api.Tests/EngineeringProducts.Api.Tests.csproj --filter FullyQualifiedName~SandboxPaymentProtocolTests` in a .NET 10 environment after NuGet restore. The local SDK is .NET 11 and NuGet restore stalled before package output; no result is claimed. Keep Stripe test keys only in a sandbox secret store, and do not enable live payment mode without separate owner approval.

## Foundation recovery

The existing artifact Blob service has versioning and both required 30-day soft-delete protections; this is resolved and must not be repeated. Any future refresh or import review remains read-only until separately authorized. Restore the existing repository-scoped `engineering-products-mac` registration first; do not provision another runner. Preserve the exact eleven-import and zero-mutation checks. State persistence, provisioning, database migration and public DNS remain separately gated.

## First product launch gate

Review the exact 1.0.1 candidate through its existing protected PR. For any authorized isolated Azure dev environment, use the existing Mac runner only if its approved network route and identity are suitable; do not provision another runner. Keep plan/apply identities, bootstrap and state bindings scoped. A plan or Apply run still needs the exact separate authorization and receipt review. Use the sandbox evidence matrix in [OPERATIONS.md](products/infrastructure-automation/OPERATIONS.md) before commercial listing.

## Azure Infrastructure Automation release gates

Review the local candidate through its protected PR. Before any commercial release, agree the supported Azure service scope and authorize an isolated Azure subscription or resource group, existing-Mac runner connectivity where supported, and scoped bootstrap and pipeline identities. Use the [customer pipeline runbook](products/infrastructure-automation/azure/pipelines/README.md) to validate the planned deployment and recovery paths against the sandbox. Hosted OIDC, Azure backend access, provider capacity and permissions, Azure DevOps approvals and Azure runtime behavior require live evidence. Keep actual sales disabled until the release and pricing are approved.

Active mission: build the complete Engineering Products Platform per the master prompt and [implementation checklist](docs/MASTER_IMPLEMENTATION_CHECKLIST.md). Maintain working local behavior across milestones; a sample UI or roadmap is not a completed product.

## Completed milestone: identity foundation

The branch now has tenant and user persistence, password hashing, short-lived signed HTTP-only sessions, tenant-admin authorization, security audit events, rate-limited Development-only password registration/login, and a same-origin account page. API and frontend tests exercise registration, login, cookie auth, role-protected tenant access, weak-password rejection and production route gating. Production requires a configured signing key and does not enable local password endpoints. OIDC/SSO, account recovery, email verification, MFA, invitations, revocation and tenant switching remain open.

## Completed milestone: tenant workspace API

The API supports persisted project list/detail/create/update/archive and environment list/create/update/archive. Tenant scope comes only from the signed session, and cross-tenant reads and writes return 404. The PostgreSQL migration and 74 API tests passed in hosted CI run [42289581701](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42289581701).

## Current `main` update — 2026-11-25

The account page, tenant-scoped workspace API/UI, IaC network package generator, catalogue search/details, pricing, currency and integrity display are now integrated on `main`. API tests cover session behavior, workspace isolation and the published-only catalogue. A local PostgreSQL 16 test database has been migrated and the EF model snapshot is consistent.

### Product Factory local vertical slice — 2026-11-25

The public GitHub issue research flow, tenant-persisted evidence, rules-based validation, operator-entered weighted scoring, human-authored solution proposals, and one fixed-template package draft are implemented and demonstrated in a real local Codex browser at `/console/product-factory`. The app created and persisted public evidence, validated one low-confidence finding without overstating it, stored score 40, saved a human-authored proposal, passed all four template tests, inspected the ZIP/manifest and persisted a private `$5.00 USD` draft with SHA-256. No AI provider was configured or called. The proposal and package are not claimed to reconcile live worker state; the template performs issue CSV summaries.

The additive migration was applied to local disposable PostgreSQL `engineering_products_test`; EF reports no pending model changes. The API and web processes remain available locally at ports 8080 and 3000. Final verification passed: API build and 79/79 tests, template 4/4 tests, TypeScript check, Next.js production build, `git diff --check`, migration schema/history query, generated ZIP checksum and archive test. Codex browser demo confirmed persistence after reload, authenticated draft download and audited transition to `PendingApproval`; no publish action exists.

### Five standalone product packages — 2026-11-25

Five local Python CLI packages were assembled and verified: Engineering Issue Triage CLI, Credential Tripwire, Image Baseline Guard, Service Readiness Probe, and Environment Contract Auditor. The four new utilities address repository credential exposure, mutable/unsafe Dockerfile baselines, bounded readiness checks, and config-key drift. Their sourced engineering rationale, alternatives, and limits are in `products/DELIVERY_CATALOG.md`; it does not claim validated sales demand. Product metadata marks every candidate `tested-candidate-unpublished`; the suggested `$5 USD` price is inactive.

`python3 products/package_delivery.py` built ZIPs in `artifacts/delivery-products/`, extracted each into a temporary directory, ran tests and its main use case, checked its metadata/docs/preview/entrypoint and archive, and ran the redacting source scanner across each extracted package. Result: five packages passed, 16/16 tests, five use-case smoke checks, no credential finding/skip. Digests are recorded in `artifacts/delivery-products/SHA256SUMS`. Python 3.9+ standard library only; users extract and invoke the documented CLI. These files are local artifacts and do not create public listings.

Added shared brand tokens/focus ring/console color accents, reusable product card/visual components and a first-party cloud-foundation SVG. Frontend typecheck and optimized production build passed. Scope remains partial: the visual tokens and product presentation do not redesign every app route; product management/approval/publication, production identity/payments, five actual persisted catalogue listings, full AI agents/token controls, and responsive/admin verification remain open. No commit, push or publication occurred.

Current runtime/test caveat: the final optimized `next build` succeeds, but both `next start` and the generated standalone server fail on this host because the emitted server chunk layout cannot resolve `./611.js` / `./vendor-chunks/next.js`. The local Development server is restored at `http://localhost:3000`; the API readiness endpoint is healthy at `http://127.0.0.1:8080/health/ready`. Playwright's 12 E2E cases did not execute because Chromium is missing; its download completed to `/tmp`, but extraction stalled and was stopped. The real Codex in-app browser was used for direct route review.

Not implemented: actual nine-agent AI orchestration/provider integration, scheduled research worker, existing-solution comparison, automated solution generation, arbitrary product sandbox, independent security/dependency scan, SBOM/provenance, approval decision, publication, customer purchase/download or production deployment. Continue with tenant-isolation tests, extracted-package install verification, real sandbox/security gates, durable scheduler/provider budgets and a reviewer decision flow. Preserve the no-push/no-production scope.

The public `/about` experience presents the approved platform history, supplied impact figures, and ecosystem vision; it links to the real catalogue. Existing product versions are immutable in the deterministic package builder, and demo seeding cannot silently replace a published artifact.

## Final platform re-audit — 2026-11-25

- Fixed API catalogue integration tests to clean their own product/listing/release fixtures in `finally` blocks. The existing eight clearly named test-fixture listings in the disposable local test database were unpublished without deleting their rows.
- Built and seeded `Sample Cloud Foundation` 1.0.0 through the Development-only deterministic demo seeder. Its five-file educational ZIP is under ignored `artifacts/demo/`, has SHA-256 `408ccf82de5fd113aa6e9f17fa167abcf5e57284017931a39da2c93021eed11`, and the API catalogue reports the same digest. It is documentation-only; no executable install or provisioning scripts are included.
- Expanded About with a fact-checked problem-to-private-draft workflow and explicit capability boundaries. Updated the web README to reflect Development accounts and the missing commerce capabilities.
- Verified: API build (0 warnings/errors), API tests (79/79), frontend TypeScript check and optimized build, Product Factory package tests (4/4), API readiness HTTP 200, Codex browser homepage/About/catalogue search+filter/sample detail/account/product module/Product Factory research and deterministic validation. Browser registered a local demo account; generic GitHub issue research persisted 10 leads and one selected opportunity correctly remained Low confidence / Researching with one independent repository.
- Still incomplete: customer checkout and purchase history, orders/entitlements, secure customer downloads, product-owner CRUD, approval decisions/publishing, public user/admin management and production OIDC. Product Factory AI agents, model/token cost tracking, scheduler, external-solution comparison, OS-isolated build execution, security scanning and SBOM/provenance are unavailable. Purchase route returns 404; no purchase was simulated or claimed. Browser runtime invariant errors from the initial shared `.next` build/dev-server collision were cleared by restarting the confirmed local Next dev process; subsequent navigations rendered without an overlay.
- Current local URL: `http://localhost:3000`. This remains a local development demo, not a production-ready release. No commit, push or deployment occurred.

## Local simulated commerce vertical slice — 2026-11-25

- Added additive migration `20261125150000_AddDevelopmentCommerce`: release artifact path, simulated purchases and tenant/user/release-linked entitlements. A nullable expiry and revocation timestamp are checked at download. The migration was applied to `engineering_products_test`; EF reports no pending model changes.
- Added Development-only authenticated purchase, purchase history/detail, and secure download APIs. The stored payment status is `simulation-only`; there is no payment method or provider and no money is collected. The API verifies package existence and SHA-256 before granting an entitlement and again before download, prevents path traversal/symlink traversal, uses no-store cache headers and audits success/denial/integrity failure. Production checkout and download routes return 503.
- Added a strict same-origin commerce proxy, product detail simulation controls, account purchase history and entitled download links. UI text labels simulation throughout.
- Browser completed the full local flow with a Development test account: published sample at `$49.00`, simulation record and entitlement, account history, authorized ZIP response. Downloaded ZIP hash matched `408ccf82de5fd113aa6e9f17fa167abcf5e57284017931a39da2c93021eed11`; archive integrity passed and the five expected documentation files were present. No real payment occurred.
- Regression evidence: API suite passed 81/81 including auth, tenant isolation, order idempotency, hash-tamper rejection and Production fail-closed routes; frontend TypeScript/build passed; worker reseed passed twice with unchanged published bytes. Remaining: product-owner CRUD, reviewer approval decisions and publication, real payment provider, production-grade artifact ingestion/quarantine/scanning, production identity, revocation administration, complete admin/user-management, AI agents/scheduler/token budgets, and full responsive/network audit. The sample product remains documentation-only. Not production ready.

## Remaining work

1. Run the browser E2E suite on a host where Playwright Chromium installs and launches. The local headless-shell installer stalled before creating the executable.
2. Validate upgrades from the exact pre-integration `main` database schema, in addition to the verified fresh migration path.
3. Implement private artifact storage, upload inspection, quarantine, independent approval and immutable publication before enabling customer access.
4. Implement production OIDC/SSO and the full membership/scoped-role model; local password registration is Development-only.
5. Implement paid-commerce boundaries only with a verified provider sandbox/webhook, then entitlements and short-lived authorized downloads. No fake payment success.
6. Add the functional or explicitly disconnected workflows, APIs, persistence, and tests for remaining engineering modules.
7. Complete security, Compose, deployment, backup/rollback, and production operations review. No deployment is authorized in this task.

Read `PROJECT_HANDOVER.md`, `PROJECT_STATUS.md`, `NEXT_STEPS.md`, `DEMO_GUIDE.md`, `TECHNICAL_DECISIONS.md`, `AGENTS.md` and `DECISIONS.md` first.

## Safety

Preserve current work and branches, including IaC PR #10. No force-push, reset, clean, or branch deletion. No hardcoded credentials, live payment activation, paid infrastructure, cloud apply or production deployment without explicit owner approval. External adapters must show disconnected status when unconfigured. Prefer localhost Compose for final presentation while no hosting target is configured.

## Marketplace candidate integration — 2026-11-25

Five existing Python product ZIPs are verified and now have a Development-only worker registration path. `--verify-delivery-candidates` checks source metadata, the exact existing ZIP checksum file, archive safety, required package files and embedded product metadata. `--seed-delivery-candidates` creates missing records transactionally at $5 USD with release status `pending-review` and `IsPublished=false`; it never publishes or changes existing state. Compose mounts packages read-only for secure artifact resolution and runs the registration command after seeding the existing sample.

The no-database verifier, API/worker builds and focused archive/manifest tests (18/18) passed. A new temporary PostgreSQL 16 cluster and database under `/tmp` received all five rows after existing migrations were applied; SQL confirmed each path/hash, 500 USD cents, `pending-review`, and `IsPublished=false`. A second seeder run confirmed idempotency. The full API/PostgreSQL suite passed 81/81 against this isolated database, and a post-test query confirmed all five candidate rows remained. This temporary database is separate from the already-running API on port 8080 and must not be treated as the platform's persistent catalogue. The separate API on 8081 returned healthy with no public candidate listings. The Codex browser search also showed no published Credential Tripwire result and no console warnings/errors. Do not approve/publish until reviewer authorization and actual scanner results exist; no malware scanner is available here.

Continue with product-owner persistence/upload, a configured reviewer/platform-admin boundary, explicit review/audit lifecycle, and tenant/user administration; add API authorization/tenant-isolation tests before exposing those operations. The existing account commerce flow is Development simulation only. Production OIDC/payment, production Next.js runtime resolution, browser E2E, and full route visual review remain unresolved. Preserve the dirty `main` worktree and do not push, deploy or publish.

## Current continuation — marketplace workflow verification

Review APIs, history/audit, separate publication authorization, reviewer UI, and same-origin review proxy are present. `Marketplace:ReviewerUserIds` and `Marketplace:PublisherUserIds` must be configured with intended account IDs; defaults are empty. API suite passed 82/82 on an isolated disposable PostgreSQL cluster; API/worker builds, frontend lint/build, five package suites (16/16), and `git diff --check` passed. The additive decision migration was applied to that disposable database only.

Before claiming live integration, start the intended persistent application database/API/frontend, apply the additive review migration, verify the five seeded records and artifact paths/hashes through SQL and the actual API, configure authorized reviewer/publisher accounts, and inspect the workflow in the browser. Current session has no Docker CLI and shell connections to ports 5433, 8080, and 3000 fail. The existing browser tab showed no published Credential Tripwire result, but navigation to the new review route timed out. Do not treat prior development-DB row verification or the isolated test DB as a currently running Compose application. Do not publish candidates: no malware scanner or scan execution/quarantine workflow is configured, and approval correctly remains blocked.

Remaining scope includes tenant-bound product ownership, owner CRUD/draft/version/upload/screenshots/pricing/resubmission, scan-result model/execution/quarantine, and user/admin management (search, roles/status/workspace associations, ownership, commerce history, and audit administration). `ProductRecord` has no owner association; define owner and platform-admin authorization semantics before adding these routes. Keep all candidates private. No pushes or deployment.

## Portfolio master implementation continuation — 2026-11-25

The first bounded lifecycle slice is complete and tested: tenant-scoped owner drafts, metadata/pricing, safe ZIP upload, immutable version registration, CSRF token flow, private submission, separate reviewer decision, and tenant-isolation coverage. Additive ownership migration was applied only to disposable test PostgreSQL; EF reports no pending model changes. API suite 83/83, web lint/build, package suites 16/16, and all-five package verification passed. Live application/Compose migration and browser verification were not performed.

### Exact remaining implementation sequence

1. Bring up the intended demo Compose stack on an available Docker host, apply pending migrations there, reconcile `engineering_products_test` versus Compose `engineering_products` without overwriting existing data, and browser-verify `/console/marketplace/products` and `/console/marketplace/reviews` with authorized test accounts. Keep the five seeded candidates private.
2. Add a real scan-result model (scanner/version, time, findings, status, quarantine), integrate an available approved scanner, and test clean, finding, unavailable, timeout, and quarantine paths. Until then, do not approve or publish any package.
3. Finish owner lifecycle: screenshots with type/size/ownership checks, edit/resubmit UX for changes-requested, rejection rules and history, archive/retention semantics, stronger tests for tampering/oversize/unsafe ZIP and failed storage, and configured durable private artifact storage.
4. Define platform-admin and workspace user/account-status/role semantics, then implement admin user search and audit/history management with tenant-isolation tests. Do not add generic role mutation before its authorization model is documented.
5. Implement product modules in dependency order using actual APIs and configured adapters where available: DevOps pipeline execution/history; IaC plan/policy/inventory/drift without automatic destructive apply; DBOps safe PostgreSQL inventory/migration review; Monitoring OTel/Prometheus integrations; then ArgoCD, Helm, and the unified AI & Data product with its four solution domains. For unavailable external accounts, implement real adapter contracts and contract/failure tests and mark `CONFIGURATION_REQUIRED`, not connected.
6. Remove or clearly isolate the console's remaining illustrative dashboard metrics, synthetic health/environment rows, demo integrations, and fake execution results before presenting it as operational UI. Replace with real backend data or explicit unavailable/configuration-required states.
7. Implement ingestion, ETL/ELT, schema/data-quality, lineage and data-observability solutions inside AI & Data's DataOps domain. Keep DataOps separate from DBOps at the solution boundary.
8. Finish production identity, secure secret storage, durable jobs/retries/cancellation, artifact object storage/signing/SBOM, dependency/container scanning, backup/restore drills, SRE telemetry, E2E accessibility/responsive coverage, and deployment/runbook validation before production readiness.

The authoritative product-by-product evidence is in `PRODUCT_ACCEPTANCE_REPORT.md`; integration status is in `INTEGRATION_MATRIX.md`. Ten-product acceptance criteria remain unmet. Do not mark any roadmap item complete, deploy, publish, make real purchases, push, or discard existing work without the corresponding authorization and evidence.

## Azure DevOps Variable Search verification continuation — 2026-11-26

`products/devops/ado-variable-search` is a package-validated private candidate, not a registered or published product. The v1.0.7 package and no-database Product Factory checks are complete. Remaining evidence, if authorized, is a remote CI run, read-only testing against a dedicated Azure DevOps test organization with least-privilege identity, and malware scanning with an approved scanner. Record permission behavior and completeness. Do not publish or deploy as part of these checks.

Known query boundaries are documented in the package: only accessible projects/build definitions/variable groups and optionally configured pipeline YAML files are searched. Arbitrary repository YAML, recursive template expansion, soft-deleted definitions, classic Release pipelines, runtime expansion, and Key Vault contents are excluded. Preserve the unrelated dirty worktree and existing branch state while continuing.

## Follow-up after truthful console status — 2026-11-25

The console no longer displays synthetic operational state. Its overview now probes configured API liveness/readiness and the published catalogue through `/api/platform/status`; product capability pages disclose implementation limits. Frontend typecheck and optimized production build passed, and `git diff --check` passed. Playwright could not launch its browser tests because the local Chromium executable is missing; run the suite in CI or after installing the configured browser. Next, bring up the intended demo stack on an available Docker host and verify the health/status route and authorized marketplace owner/reviewer flows against that stack without touching production data. Continue the marketplace scanner and lifecycle gaps above; production remains blocked on configured scanning, durable storage, and full acceptance evidence.

## AI & Data implementation continuation — 2026-11-26

Architecture correction recorded in [DECISIONS.md](DECISIONS.md): AI & Data is one versioned product with AIOps, MLOps, LLMOps and DataOps solution domains. The new central catalogue at `/ai-data` imports the product manifest and filters solution records by domain/cloud/technology/deployment/maturity. The prior AIOps/MLOps/LLMOps dashboard-only entries were consolidated; legacy console URLs redirect to the central product catalogue.

### Verified slice and exact maturity

`products/ai-data/engineering-ai-data` contains one tested AIOps Signal Analyzer CLI candidate. The package bounds CSV input size/rows, validates timestamps and finite values, scores per-series anomalies using median/MAD, groups nearby anomalies and emits low-confidence evidence-based investigation leads. It does not establish causality, send alerts or execute remediation. It is cloud-neutral at the CSV boundary only. Package metadata, README/install/use/config/security/troubleshooting/changelog/version/preview, architecture diagram, operations runbook, tests, and example are present. GitHub Actions and Azure DevOps package-validation pipelines run tests and extracted-package verification.

Local verification on 2026-11-26: AIOps tests 4/4; shared solution standards tests 35/35; six-package build/extract/test/smoke/checksum verifier passed; Product Factory no-database candidate validator accepted all six private packages and their SPDX sidecars; frontend typecheck/production build passed; worker build succeeded with two NU1900 warnings because NuGet vulnerability metadata could not be reached; `git diff --check` is recorded after the final documentation update. AI & Data v1.0.2 is retained as a new version beside the original immutable v1.0.0 artifact. Browser E2E could not be run because local Playwright Chromium is not installed. No candidate was database-seeded or published; malware scanning is not configured. Do not claim public marketplace download or production deployment.

### Shared standards engine extension — 2026-11-26

The shared framework now has independently tested identity/IAM, IaC, CI/CD, observability, secret/container, safe-ZIP, malware-adapter and report-schema checks under `tools/solution_standards/checks/`. The versioned acceptance report contract is `shared/schemas/acceptance-report.v1.schema.json`; v1 solution manifests remain compatible. Checks report `APPLICABLE`, `NOT_APPLICABLE`, `NOT_IMPLEMENTED`, `NOT_VERIFIED`, `NOT_SCANNED`, `PASSED`, `FAILED`, or `WARNING`, with applicability reason, file, severity and remediation. A failed check makes the report `REJECTED`; unavailable evidence remains explicit.

`products/package_delivery.py` now extracts each package into a temporary directory, creates a clean Python virtual environment, executes maintained test and smoke allowlists with timeouts and POSIX CPU/file-size/core limits, validates archive structure, generates/verifies SPDX 2.3 source-file SBOMs, runs installed malware scanning when available, and writes versioned acceptance reports. Product Factory verifies report checksum/identity/status plus the exact SBOM/archive member hashes before candidate registration. On an actual scanner detection, delivery records a failed report and copies the artifact into collision-safe private quarantine; this host has no ClamAV, so actual packages remain `NOT_SCANNED`.

Applied to the six private delivery packages: all six extracted test/smoke sets passed, none had a static `FAILED` finding, and reports are `PARTIAL` due to unavailable malware scanning; AI & Data additionally records that Azure DevOps execution was not verified. Existing Multi-Cloud Terraform source was assessed: no static security failure; Terraform format/init/validate were not run because Terraform is unavailable, and the reusable module lacks a SECURITY.md. The repository Azure DevOps YAML parses but its development deploy stage contains a placeholder success step and no rollback; the check correctly reports failure. A repository GitHub Actions workflow has one unpinned action reference warning. No product source was changed to suppress these findings.

Local verification on 2026-11-26: standards tests 35/35; AIOps tests 4/4; six-package extracted build/test/smoke/checksum/SBOM/acceptance workflow passed; Product Factory no-database verifier accepted all six candidates and reports; worker build succeeded with two NU1900 warnings because NuGet vulnerability metadata could not be reached. Existing AI & Data v1.0.0 and v1.0.2 ZIPs remain intact; v1.0.2 SHA-256 is `11ffc071a6f3c9043fd2752d83ba07bd683959858cbe685efd1f486149372551`. Browser E2E, actual malware scanning, cloud authentication/deployment, database registration, approval and publication were not performed.

### Continue in this order

1. Add schema-driven sample-configuration validation; actual Terraform format/validate and Kubernetes/Helm/Prometheus schema-tool adapters; dependency/runtime SBOM coverage; and authorized external CI execution evidence. Keep unavailable checks `NOT_VERIFIED`.
2. Configure an approved real malware scanner and verify clean, infected, timeout, error, report, quarantine and registration-block paths in a controlled environment. Until then approval remains blocked.
3. Correct the root Azure DevOps placeholder deploy step and pin the remaining GitHub action reference after reviewing its immutable SHA; add tests for these repository pipeline changes.
4. Continue the AI & Data product backlog below: add multiple independent AIOps solutions and implement MLOps, LLMOps and DataOps solution libraries. Keep each provider integration-specific and do not claim cloud compatibility without a real adapter.
5. With a Docker-capable Development stack, verify candidate registration, private artifact access, review decisions, approval gates, and authorized download. Do not publish publicly or enable payments without explicit authorization.
6. Run browser E2E for the unified catalogue and redirects when Playwright Chromium is available.

### Continue in this order

1. Extend the shared engine with reusable rule adapters for configuration schemas, secret/IAM/OIDC checks, IaC and monitoring validation, scanner results and clean-install evidence. Keep each unavailable check explicitly `NOT_RUN`/`NOT_SCANNED`; do not treat the current source-only SBOM as runtime dependency coverage.
2. Complete AIOps beyond offline detection: implement multiple independently useful solutions, real bounded telemetry adapters and failure/credential controls, topology-aware correlation/RCA with confidence calibration, alert delivery adapter contracts, and a controlled remediation allowlist requiring explicit human approval. Test no-credential, unavailable, timeout, duplicate, malformed, and denied/destructive cases. Add provider-specific AWS/Azure/GCP implementations only with truthful cloud support claims.
3. Build the MLOps domain as multiple independently installable/versioned solutions covering dataset prep, experiment tracking, registry, evaluation/deployment and drift monitoring. Start local/offline and add provider-specific deployment/IaC only where verified. Avoid claiming models are trained/registered if the workflow is not executed in CI.
4. Build LLMOps as separate prompt/version, RAG, evaluation/guardrail and observability/cost solutions. Add provider interfaces with explicit configuration-required states, secret-store integration, spend/token bounds, PII controls and failure tests. Do not make provider calls without configured credentials/authorization.
5. Build DataOps solutions for ingestion, ETL/ELT, orchestration, schema and quality checks, lineage, observability and lake/warehouse automation. Keep DataOps distinct from DBOps.
6. For each solution, add actual source, reusable automation, IaC/cloud-specific manifests, Kubernetes/Helm only where applicable, GitHub Actions and Azure DevOps templates, configuration/secrets integration, tests, observability, diagrams, README, troubleshooting and operations docs. Do not add empty placeholder files; mark unavailable integrations `CONFIGURATION_REQUIRED`.
7. Verify each extracted distributable and install it in a clean environment; run configured execution/tests; generate SHA-256, SBOM/provenance where supported; validate cloud deployment plans without applying or spending cloud resources. Keep artifacts in the existing private Product Factory/marketplace review path. Configure and verify malware scanning before approval.
8. In a Docker-capable environment with intended Development accounts, verify candidate registration, private artifact access, review decisions, approval gates, and authorized download end-to-end. Do not publish publicly or enable payment without explicit owner authorization.
9. Install Playwright Chromium or use CI to execute the revised frontend tests, including the unified AI & Data catalogue filters and legacy-route redirects. Verify responsive UI and accessible filter controls.

## Marketplace launch freeze — 2026-11-26

This earlier launch-freeze milestone supersedes product-development continuations. Its deployment decision is now superseded by the AWS/GCP free-tier assessment below; the marketplace is still not live.

Read [LAUNCH_READINESS_REPORT.md](LAUNCH_READINESS_REPORT.md), [LAUNCH_PRODUCT_PORTFOLIO.md](LAUNCH_PRODUCT_PORTFOLIO.md), [PRODUCTION_DEPLOYMENT_REPORT.md](PRODUCTION_DEPLOYMENT_REPORT.md), and [POST_LAUNCH_ROADMAP.md](POST_LAUNCH_ROADMAP.md) before continuing.

The earlier checklist is historical. The current AWS/GCP decision and required next owner action are in the latest assessment at the end of this file.

The root Azure pipeline's fake-success deployment placeholder has been replaced with an explicit failure until the deployment target and provider task exist. Shared standards tests pass 39/39. Existing candidate details are hidden from unauthenticated public pages; keep all package artifacts private pending approval.

Do not mark AI & Data complete until multiple independently usable solutions in all four domains pass the above criteria, with installation, configuration, execution, tests, security, packaging and marketplace artifact flow verified. Production readiness is a separate milestone.

## Latest marketplace blocker execution — 2026-11-26

This update supersedes older next-task statements that ClamAV/Chromium/PostgreSQL/current-source API/npm audit were unavailable. The latest seven exact candidate versions have current ClamAV clean archive and extracted-tree evidence; EICAR was detected; Product Factory no-database verification passed 7/7. Five Python reports are `ACCEPTED`; AIOps 1.0.2 and ADO Variable Search 1.0.7 remain `PARTIAL` for remote CI/identity evidence. Keep all candidates private; no registration, approval, publication, deploy, commit, or push occurred.

Current local checks: shared standards 41/41, API/PostgreSQL 83/83, full npm audit zero vulnerabilities, frontend lint/build passed, Playwright desktop/mobile 19 passed and the isolated unavailable-API case 1/1 passed. Current-source API runtime verified health 200 and unauthenticated owner/reviewer 401 with security headers.

**Status: `BLOCKED_BY_TECHNICAL_FAILURE`.** Continue the release freeze. Implement and verify production OIDC and roles, private durable object storage, database migration/recovery, backup/restore, operational monitoring and incident response, a protected deployment and rollback workflow, then complete external production verification. Azure is out of scope for the AWS/GCP $0 deployment task; no provider is selected. Obtain the owner's project/URL/budget and deployment-owner decisions before provisioning; do not start new product development before a live release is verified.


## AWS/GCP free-tier deployment assessment — 2026-11-26

Current status: `BLOCKED_BY_COST_REQUIREMENT`. GCP Cloud Run is available in Mumbai within quotas, but first-party PostgreSQL and India-region free artifact storage do not meet the task's requirements. AWS Free plan is temporary. Neon Free is an external database/object-store option whose evaluation is authorized; no account or project is configured. It has 1 GB Postgres, 5 GB object storage/transfer, Singapore as nearest region, limited recovery and no uptime SLA. See the official limits and exact constraints in [DEPLOYMENT.md](DEPLOYMENT.md).

Do not provision AWS/GCP resources or use temporary credits. Next action is to establish a verifiable zero-cost GCP-to-Neon network path or obtain explicit approval for a bounded egress budget. The owner has authorized Neon evaluation, but has not authorized billable GCP egress. After that, implement the corresponding provider-specific object-storage adapter and deployment IaC, then validate migrations, storage authorization, backups, cost controls and external health. `gcloud`, `aws`, Terraform, Docker and provider credentials were unavailable locally; no deployment occurred.


## AWS Mumbai deployment follow-up — 2026-11-26

**Current status: `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` and `BLOCKED_BY_TECHNICAL_FAILURE`.** Latest owner instruction accepts AWS estimates and selects small-launch ($59.19/month including GST planning), with $129.26 as upper planning reference. The former $25 cost guard is removed. `aws`, Terraform and Docker are not installed/configured here; database bootstrap/recovery, production identity, isolated workers and protected deployment/rollback also remain incomplete.

Before provisioning: configure AWS account/region access, remote encrypted state and protected GitHub OIDC; complete disposable-database migration/bootstrap and recovery tests; implement production OIDC; finish isolated ClamAV/Product Factory workers; build/test immutable assets; validate Terraform/Checkov; and implement protected deployment/rollback workflows. The user authorized using the accepted AWS strategy and pricing, but no AWS account credentials/role are available in this environment. See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md) and [AWS Terraform module notes](infrastructure/terraform/providers/aws/marketplace/README.md).

## Azure deployment handoff — 2026-11-28

Azure implementation is on local `main`. Status is `TERRAFORM_IMPLEMENTED`, `BOOTSTRAP_REQUIRED` and `BLOCKED_BY_EXTERNAL_APPROVAL`. The next Azure milestone is to obtain approval for the target subscription, region and budget, configure protected GitHub `production` on `main`, and run the one-time administrator bootstrap and state migration. A successful approved GitHub plan must verify exact Entra trust and remote state access before any ordinary apply. After foundation apply, complete private PostgreSQL role setup, Key Vault secret provisioning, image/migration deployment, smoke checks and recovery drills. See the [Azure production runbook](infrastructure/terraform/azure/README.md).

Keep marketplace rollout separate from hosting verification. Production customer identity, the Azure Blob adapter and isolated Product Factory/publishing workloads remain open. Prior AWS decisions and evidence remain in the repository.

## Azure pre-bootstrap correction handoff — 2026-11-28

Keep bootstrap local and encrypted. Obtain approval for authenticated read-only Azure and GitHub preflight and resolve or record the remaining security decisions before any bootstrap plan or workflow publication. Use existing `tfstate` state only after reconciling ownership of the three keys. No separate bootstrap container, import, state migration, RBAC change or federation change is authorized. See the [corrective verification report](infrastructure/terraform/azure/PRE_BOOTSTRAP_VERIFICATION.md).

## Azure launch handoff — 2026-11-28

Use `tfstaterk/tfstate` only after authenticated existence and ownership verification. Preserve the legacy container and keep bootstrap state encrypted and local. Confirm usable credit and expiry, resolve security decisions, and get review before publishing workflows from local `main`. Then verify the existing OIDC trust and review a non-destructive Azure plan. See the [launch evidence and blockers](infrastructure/terraform/azure/LAUNCH_VERIFICATION.md).

## Infrastructure-only deployment gate — 2026-11-28

Verify that all existing workflow registrations are disabled and there are no queued or active runs before publishing the local freeze and dedicated dispatch. Configure protected main and the production environment and confirm the live existing federation. Verify resources, credits and state lineage before planning, then review exact non-destructive resources and cost before any apply.

The freeze is published and verified. Keep it in place. Resolve private-repository GitHub protection eligibility, identify an independent deployment reviewer, and obtain authenticated read-only Azure evidence before dispatching the dedicated workflow.

### Current infrastructure dispatch gate

The GitHub Free path supersedes the protection and environment prerequisites above for the dedicated infrastructure workflow. Before dispatch, confirm that the existing Entra credential matches the immutable main-branch subject and confirm ownership of the selected backend state. Keep all 12 launch workflow registrations disabled.

### Fresh West India deployment gate

Run the dedicated preflight to verify the existing OIDC identity, backend controls and West India provider availability. Foundation plans require the configured network, including a separate private endpoint subnet, the database administrator secret, the existing deployment principal object ID, and approved budget and operator contact inputs. Preserve the backend and keep the 12 launch workflows disabled.

### Self-hosted launch gate

Use the online `engineering-products-mac` runner to verify OIDC, backend and West India preflight. Foundation configuration still needs repository variables for network, resource names, database settings and the approved budget. The OIDC, database administrator and optional backend key secret names are present.

The Mac runner is working. Azure Login reached subscription discovery and returned “No subscriptions found”. Inspect the configured subscription and effective service-principal access before retrying. Repository variables also remain unset.

For a retry use **Actions → Azure infrastructure only → Run workflow** on `main`, with `preflight` and `foundation` selected and all optional inputs empty. Re-run jobs reuses the existing dispatch and is rejected.

Historical note: an earlier preflight reported Blob versioning disabled on the existing state backend. A later preflight reported it enabled. Do not repeat this storage operation without a fresh, separately authorized read-only finding. Configure or verify any missing repository variables only through authorized repository settings.

Blob versioning is now enabled. Correct `AZURE_DATABASE_SKU` to the approved AzureRM tier-prefixed SKU and `AZURE_MONTHLY_BUDGET` to a positive number in the subscription billing currency. Review the current West India provider evidence before planning. Keep the approved CIDRs, backend and OIDC configuration in place.

The selected foundation region is now Central India. Check the latest preflight for exact provider registration and SKU blockers before planning. Retain the existing backend and approved network ranges.

Review the local read-only OIDC IAM verification diff before publishing or dispatching. A live pass is required before a fresh foundation preflight and plan.

Review the IAM diagnostic refinement before publishing it. Then run a fresh `verify-iam` for `foundation` to identify the exact delegation outcome before any correction is authorized.

### Application launch sequence

Apply run 46256803875 lost its runner while applying. Read-only inventory run 46315618996 found serial 4, 24 managed instances, and a lease on `foundation.tfstate`. The `inspect-recovery-lock` operation reads only the lease metadata and reports whether the owner matches the runner, without exposing the lease identifier. After owner verification, confirmation that no writer is active, and explicit unlock approval, preserve a protected state snapshot and reconcile the existing resources before planning. Candidate imports from the inventory include the artifact account, three private DNS links, and the application and database NSGs. Verify exact Azure IDs, ownership, child resources, and subnet associations before selecting imports. Keep the ordinary Apply guard in place.

Foundation Apply run 46255625708 found the same 52 additions but stopped on a changed fingerprint. Use the foundation-only `diagnose-plan` operation with the existing lineage and serial to compare two plans within one run. It reports schema paths and ordering differences without values and exits before Apply.

Diagnostic run 46256097292 isolated the difference to ordering of the same entries in `relevant_attributes`. The fingerprint sorts only that array. Review a new foundation plan from the updated commit before applying.

The approved foundation plan is still the latest successful plan, and the follow-up validation was canceled before the fingerprint check. Verify Foundation Apply and the live private database and vault access before application publication. The protected application workflow remains frozen. Once eligible protection and launch authorization are in place, follow the existing [application release steps](infrastructure/terraform/azure/README.md#plan-apply-and-release) using one signed candidate for both separately reviewed stack applies.

## Foundation reconciliation after verified backup

The read-only `plan-foundation-imports` operation in **Azure production application deployment** checks the serial-4 blob against the approved ETag and backup SHA-256, uses an isolated local state copy and existing OIDC identity, and guards all eleven exact candidate IDs. Manually run on protected main only after pinning `AZURE_FOUNDATION_RECOVERY_SHA` to the merged commit. Leave all other inputs blank and the migration checkbox unchecked. An accepted targeted plan is evidence for separate import approval. It neither writes remote state nor certifies the full foundation plan.

After approved reconciliation, generate a fresh full foundation plan. Review the new Container Apps environment, private PostgreSQL and database, DNS and private endpoints, storage access, and the apps subnet NSG association. The ordinary create-only guard currently rejects that association on an existing subnet. Review a narrowly scoped recovery path once the fresh plan establishes the exact diff. The infrastructure workflow also requires an organization-compatible OIDC path before execution. Keep foundation Apply separate from migration and release. Retain publication run 46467002574. Verify candidate provenance rules for the final reviewed commit before planning migration or release. Verify the storefront and same-origin API health externally after release.

## AKS launch gates

The verified serial-4 backup tracks no AKS or Container Apps environment. A current Azure inventory found the marketplace VNet and no AKS cluster or PostgreSQL server. Reconcile the existing state before reviewing the AKS foundation plan. Keep the old Container Apps migration and release operations idle.

Before planning, verify node SKU availability and quota, and review the node subnet, service CIDR and overlay pod CIDR against the live VNet, its peerings and connected networks. The deployment principal needs approval for the exact AKS control-plane network delegation. Its existing conditional five-role grant does not include Network Contributor. Confirm private cluster API reachability from the release runner and review its narrowly scoped Kubernetes permissions. Confirm the ingress controller, both public DNS names and a valid TLS certificate before rendering production values.

Plan, review and apply foundation separately. Verify PostgreSQL and its private DNS from the cluster, seed the scoped Key Vault references through the existing approved process, and verify the two pinned image signatures, provenance and executable platform before migration. Deploy the migration chart and record Job completion before deploying the application chart. Then verify rolled-out replicas and external TLS, frontend content, and API readiness. The charts and foundation configuration are prepared; approved AKS workflow operations and live tests still need implementation.

### AKS workflow inputs and existing Mac runner

- **Azure production application deployment**, protected `main`, `operation=plan-foundation-imports`, every other field blank and migration review unchecked. Keep the commit-specific recovery pin. Expect exactly 11 imports and zero mutations. Any changed attributes stop the process. The AKS root variables remain optional for this isolated targeted plan.
- **Azure AKS production release**, protected `main`. All jobs use the existing `engineering-products-mac` runner. The repository currently has no AKS cluster, so no private connection can be tested. If a future cluster's private endpoint is unreachable from the existing Mac, inspect existing approved network paths and propose the smallest secure change; do not add a runner or VM. Keep Entra user kubeconfig, private FQDN, namespace-scoped deployment access, the production guard, and exact protected-main pin in `AKS_RELEASE_APPROVED_SHA`.
- `verify-aks-network` reads the VNet, subnet ranges and peerings. Set `AKS_NODE_CIDR`, `AKS_SERVICE_CIDR`, `AKS_POD_CIDR`, and reviewed `AKS_CONNECTED_CIDRS` (JSON array of connected networks outside the reported peerings). The node SKU is `Standard_D4s_v5`, the minimum four vCPUs per system node. Do not schedule zonal nodes in Central India zones 1 or 3 under the current subscription restriction. Confirm CPU quota and actual capacity before Apply. Azure listed USD 0.202 per Linux node-hour, about USD 295/month for two nodes at 730 hours, before cluster management, storage, logging, networking and PostgreSQL.
- After separately approved infrastructure provisioning, run `verify-aks-runner` from the existing Mac runner and `verify-aks-images`, leaving migration review unchecked. These checks verify the private endpoint and the approved publication's signed Linux amd64 images. Run `46467002574` predates the ClamAV source and is not a production candidate; publish a new candidate from the integrated protected-main commit before any release.
- Run `migrate-aks` with migration review checked only after private PostgreSQL, recovery evidence, scoped credentials and database compatibility have been verified. The Helm Job waits for completion, fails with zero automatic retries, and retains failure evidence. Investigate a failed Job before approving another migration.
- With migration complete, deploy using `deploy-aks`. The workflow verifies Job completion and the exact API image, then waits for the Helm release. Set reviewed `AKS_WEB_HOST`, `AKS_API_HOST`, `AKS_INGRESS_CLASS`, and `AKS_TLS_SECRET`. The approved cluster operator must install the ingress controller, provision the public DNS records after its IP is allocated, and issue the matching certificate using the accepted certificate integration.
- Run `verify-aks-dns-tls` and `verify-aks-external` with migration review unchecked. The former checks DNS resolution and the configured certificate. The latter verifies TLS using standard trust, the public API readiness response, and real storefront catalogue data through the frontend proxy.

### Foundation state write and provisioning sequence

Use **Azure production application deployment** on protected `main` for each stage, with migration review unchecked, `candidate_run` and `migration_run` blank, and the recovery SHA pinned to that commit. Use a fresh manual dispatch each time.

| Operation | Other inputs | Required result |
| --- | --- | --- |
| `plan-foundation-imports` | All blank | Exactly 11 imports, no writes, and an import fingerprint. |
| `persist-foundation-imports` | `reviewed_plan_sha256` from the accepted import plan | A separately approved `AZURE_APPROVED_IMPORT_PLAN_SHA256` variable matches the input and the recomputed fingerprint. Production review is required. The saved plan applies only the imports and verifies all 11 remote state IDs. |
| `plan-aks-foundation` | `state_lineage` and `state_serial` from the post-import snapshot | AKS network and CPU-quota checks, private PostgreSQL SKU validation, and a fresh foundation plan with approved creates only. |
| `apply-aks-foundation` | Same `state_lineage` and `state_serial`, plus `reviewed_plan_sha256` from the accepted AKS plan | A separately approved `AZURE_APPROVED_AKS_PLAN_SHA256` variable matches the reviewed plan. Production review is required. The guarded Apply verifies state and Azure resources afterwards. |

The ordinary create-only guard still rejects binding an NSG to an existing subnet. If the plan requests the old apps subnet association, resolve it in the reviewed configuration before approving Apply. Never reuse an earlier foundation fingerprint. After each approved write, remove its activation variable through an authorized administrative operation. The original and post-import backups stay private on the runner. If a write fails, inspect a fresh snapshot before retrying.

For Helm rollback, review the prior Helm revision and the current database schema before using a separately approved rollback. Helm deploy uses `--atomic` for release failures. Do not reverse a database migration automatically. The existing guarded migration and release operations for Container Apps are outside the AKS launch sequence.

### Reconciliation findings and required operator actions

Azure reports that the existing `apps` subnet is delegated to Container Apps and has no NSG attachment. AKS uses its own subnet. The legacy apps NSG is preserved with a new standalone Terraform address, `azurerm_network_security_group.legacy_apps`, pointing to exactly the same Azure ID. The other ten import addresses are unchanged. The guard still rejects changes to any existing association.

Historical note: an earlier refresh reported missing artifact Blob protections. Later read-only ARM verification confirmed versioning and 30-day blob/container soft-delete retention, and the guarded import plan no longer proposed a storage update. Do not rerun or repeat the storage repair. The Key Vault role assignments retain the explicit ServicePrincipal type. A redundant create-time provider option that is not returned on import has been removed.

The AKS control-plane identity `engprod-aks-control` needs Network Contributor only on `/subscriptions/<subscription-id>/resourceGroups/engineerings-product-platform-rg/providers/Microsoft.Network/virtualNetworks/engprod-vnet/subnets/aks`. The deployment identity's existing conditional delegation excludes Network Contributor. An authorized administrator must establish a narrowly conditioned delegation for that role and target scope before Terraform can create the assignment, or approve an independently reviewed bootstrap that creates the subnet and identity and grants the assignment at that exact subnet scope. Keep the cluster API private.

The existing-Mac runner stage checks private AKS DNS and authenticated namespace access, ACR HTTPS, private Key Vault DNS and HTTPS, and verified PostgreSQL TLS. The migration and app probes remain necessary to establish pod identity and database authentication.

For TLS, install the reviewed ingress controller and cert-manager, then establish a Ready ACME DNS-01 ClusterIssuer using scoped DNS credentials or workload identity. Set `AKS_TLS_CLUSTER_ISSUER` to its name. Manually run `configure-aks-tls` under the production gate before `deploy-aks`, migration review unchecked. It creates a certificate request for exactly the approved API and storefront names and waits for readiness. Configure public DNS records to the actual ingress address through the authorized DNS owner. Verify DNS/TLS and then external HTTPS after the release. No unauthenticated DNS or certificate mutation is performed by this repository.

The earlier logs identify eight additional refreshed resources (two vaults, three private DNS zones, two subnets, and the VNet), but those logs predate attribute-level diagnostics. Do not classify those differences as provider normalization or suppress them without a newly approved read-only review.

### Customer acceptance on the signed release

Use the signed API and web images for AKS infrastructure and catalogue verification. Set `AKS_VERIFICATION_PRODUCT_SLUG` to the slug of a real, approved, published listing. The external verification checks the product's name, description, category, release, price, currency and artifact digest through the API and verifies storefront rendering. It also fails if the same-origin purchase history or secure download routes are unavailable. Successful anonymous challenges establish access enforcement only. Buyer and seller acceptance must use explicitly authorized test accounts and a verified sandbox payment.

Publication run 46467002574 does not contain production customer identity or payment integration. The current API gates registration and login to Development and returns HTTP 503 for production checkout, order history and downloads. There is no payment adapter, verified provider callback or seller/platform fee ledger in that release. Adding credentials to AKS alone cannot activate commerce. Select an approved identity provider and a sandbox-capable marketplace payment provider with seller settlement and verified callback support before a separately reviewed application change. Provider-specific client or merchant IDs, API credentials and callback verification material belong in Key Vault; the exact variable names depend on the implemented adapters.

Seller product management is tenant-admin scoped and validates ZIP packages. The signed API currently stores artifacts in local files or S3; it has no Azure Blob adapter for shared, durable package storage across AKS replicas. Do not enable seller uploads with pod-local storage or enable Development authentication or simulations to make production acceptance pass. Use a reviewed Azure Blob workload-identity implementation or a confirmed approved shared provider. Admin review can be exercised after identity is wired; admin transaction management and fee settlement need real production commerce first. Rebuild only images changed by those verified application gaps, after tests and separate publication approval.

### Shared package storage on the replacement API

The Azure Blob adapter is integrated into existing package upload, inspection, promotion, metadata and read paths. Configure `ProductRegistry__StorageProvider=AzureBlob` and `ProductRegistry__AzureBlobAccount=engprodartifacts` only for a replacement image built from this code. The AKS API service account supplies Azure Workload Identity. Do not configure an account key, a connection string or a public container. Archive candidates and validated packages use the existing private `quarantine` container. Published release bytes use the private `published` container. Uploads and promotion refuse overwrites. The entitlement handler verifies SHA-256 and streams the same ETag-pinned blob without issuing a public URL.

The current AKS API identity's published-container read grant is insufficient for the existing server-side owner upload and review/promotion handlers. Review narrowly scoped data operations on quarantine and published, or move promotion to a separately authorized identity before sandbox acceptance. The workload deliberately does not delete remote objects after an ambiguous database failure. Configure an approved orphan-cleanup process with independent scope, retention and audit before enabling it.

No identity adapter, payment callback, fee ledger or transaction administration is enabled by this change. Production commerce remains disabled. Do not enable the storage setting against the old signed images, treat local tests as Azure I/O evidence, or build and publish replacement images until the sandbox buyer and seller flows have been implemented and verified.

### Stripe sandbox commerce

Run the API with `ASPNETCORE_ENVIRONMENT=MarketplaceSandbox`, a separate sandbox PostgreSQL database and a sandbox-only JWT signing key. Enable `Commerce__StripeSandbox__Enabled=true` and configure:

| Setting | Contract |
| --- | --- |
| `Commerce__StripeSandbox__SecretKey` | Stripe sandbox secret or restricted API key allowed to create Checkout Sessions and refunds. The adapter rejects live keys. |
| `Commerce__StripeSandbox__WebhookSecret` | Signing secret for the sandbox webhook destination at the public API path `/api/commerce/sandbox/stripe-events`. Use a secret store. |
| `Commerce__StripeSandbox__StorefrontOrigin` | Bare HTTPS sandbox storefront origin. Stripe redirects back to this site, but redirects never settle an order. |
| `Commerce__StripeSandbox__AdministratorUserIds__0` | Approved sandbox user GUID. The account must also hold the tenant-admin role. Additional approvals use subsequent array indices. |
| `Authentication__Jwt__SigningKey` and `ConnectionStrings__Postgres` | Sandbox-only values from the existing secret mechanism. |
| `ProductRegistry__StorageProvider=AzureBlob` and `ProductRegistry__AzureBlobAccount` | Private Azure artifact account using workload identity. The shared sandbox rejects local fallback. |
| `MARKETPLACE_SANDBOX_ENABLED=true` | Server-side frontend setting. Keep the API and frontend on the same sandbox origin through the existing proxy. |

Subscribe the sandbox webhook to `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `checkout.session.async_payment_failed`, `checkout.session.expired`, `refund.created`, `refund.updated`, and `refund.failed`. The tests cover signing with raw request bytes, concurrent duplicate delivery, a late expiry, failure without entitlement, administrator allowlisting, cross-account download denial, and full confirmed refund. Stripe HTTP is substituted by a test fixture. The PostgreSQL harness creates a fresh local cluster with a generated password, applies migrations only to that database, and deletes it afterwards. Run `bash scripts/test/postgres-api.sh` with PostgreSQL and the matching .NET SDK installed.

The listing fee is assessed at sale confirmation, at 100 basis points by default. The platform fee is 500 basis points. `Commerce__Fees__ListingBasisPoints` and `Commerce__Fees__PlatformBasisPoints` override those rates. Both use integer minor units with half-up rounding per fee in the order currency. The amounts are fixed on the order before redirecting to Checkout. Pending and failed payments record no fees. A confirmed full refund revokes access and appends the negative of each original fee. This sandbox does not issue seller payouts, process partial refunds, or activate live charges. A verified terminal refund failure preserves the paid order and requires operator review before another refund attempt.

For the current API upload and promotion handlers, the API workload identity needs blob data actions `Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read` and `Microsoft.Storage/storageAccounts/blobServices/containers/blobs/write` scoped individually to the `quarantine` and `published` containers on the configured artifact account. A read-only delivery identity would need only `blobs/read` on `published`. Do not grant blob delete, account keys, or container administration. An authorized administrator must review the narrowly scoped custom role or equivalent permissions. No live grants were applied. Azure I/O, the complete browser seller-to-buyer journey, live Stripe webhook delivery and the production identity provider are separate acceptance items. Do not publish replacement images until they are reviewed.

### Public catalogue preview on AKS

The signed publication from run 46467002574 includes an on-page DEMO label and can be used for a catalogue-only preview. The same signed API leaves real checkout, production account creation, and downloads disabled. Do not enable Development mode or Stripe live credentials. Reuse the pinned digests and keep artifact storage private. Do not build new images for the catalogue-only milestone.

After the separate recovery and foundation approvals, use the existing private AKS runner, ingress controller, and approved DNS-01 certificate issuer. On **Azure AKS production release** at protected `main`, run `verify-aks-runner`, `verify-aks-images`, `configure-aks-tls`, and then the separately approved `migrate-aks` with the migration review checkbox checked. Deploy with `deploy-aks`, then run `verify-aks-dns-tls` and `verify-aks-preview` with the checkbox unchecked. Set `AKS_WEB_HOST` and `AKS_API_HOST` to actual approved hostnames, and `AKS_VERIFICATION_PRODUCT_SLUG` to a real approved published listing. Creating the schema does not create an approved product listing. Loading a listing into the preview database requires its own review and authorization.

The preview smoke checks external TLS, live API/database readiness, a real product through both API and storefront, the demo label, and anonymous download denial. It is separate from `verify-aks-external`, which still requires the commerce account endpoints to be available. On desktop and mobile, open the home page, follow catalogue and product navigation, inspect category, description and price, and verify the preview label. Check sign-up and seller flows only on the independently approved sandbox images with isolated identity and private Azure Blob dependencies. Stripe sandbox callbacks, authenticated downloads and refunds, production migration and final release remain separate acceptance stages.

### Interactive demo acceptance

The interactive demo must run on an isolated loopback-only API and web instance. Start the API in Development using a password-protected local database named `marketplace_interactive_demo`. Use a new private directory containing `.interactive-marketplace-demo`, and set `ProductRegistry__ArtifactsPath` to its packages directory. Keep uploads, validated artifacts and delivery artifacts in separate directories under the same private root. Migrate only that local database. Invoke `python3 scripts/demo/seed-catalogue.py /absolute/path/to/EngineeringProducts.ProductFactory.Worker.dll` for eight deterministic, downloadable documentation-only samples. For the Next.js runtime, configure its loopback backend via `PLATFORM_API_URL`, set `MARKETPLACE_LOCAL_DEMO=true`, and leave `MARKETPLACE_SANDBOX_ENABLED=false`. Keep Stripe sandbox disabled on this instance so the existing Development simulation is used.

After installing Playwright Chromium, run `node scripts/verify-interactive-demo.mjs http://127.0.0.1:<web-port> /absolute/path/to/terraform-review-kit-1.0.0.zip /private/path/new-demo-accounts.json` from `apps/web`. The test stores created credentials in a private file, verifies checkout and the ZIP digest, and exercises seller draft upload and private review submission.

The read-only public gateway remains independent. If its Quick Tunnel expires, start `cloudflared tunnel --url http://127.0.0.1:60180` only for that approved gateway, then verify the public URL and blocked writes. Do not point it at the interactive Next.js or API port. A future interactive public gateway requires an explicit route policy and isolated identities. Keep the existing independent reviewer and publisher requirements, and require hash-bound ClamAV and test evidence before any seller package can be approved or published. Demo seeding publishes only the bundled authored documentation packages, never user uploads.

### Interactive demo publication and temporary HTTPS

Create the reviewer and publisher as separate demo accounts. Store the passwords in a private operator file and configure only their GUIDs in `Marketplace__ReviewerUserIds__0` and `Marketplace__PublisherUserIds__0`. The API verifies all privileged identities. The seller uploads a ZIP and submits a private release. An operator then runs `python3 scripts/demo/record-release-evidence.py PRIVATE_DEMO_DIRECTORY RELEASE_ID`. The runner checks the actual upload against the registered digest, bounds the ZIP, reads every documentation entry to verify CRC and UTF-8, and records real ClamAV results when current signatures are available.

When ClamAV signatures are unavailable, the only alternate path is a byte-identical copy of the bundled Terraform Plan Review Kit ZIP. Use `--allow-bundled-fixture` and an API running in Development with `Marketplace__AllowDemoFixtureEvidence=true`. The result explicitly says scanner-unavailable, expires after 24 hours, and remains bound to the release hash. A scanner detection or an unrelated archive cannot use the fixture path. Production continues requiring real current ClamAV evidence. Review uses `/console/marketplace/reviews`, and the separate publisher uses `/console/marketplace/publication`.

Start the interactive gateway with `node scripts/demo/interactive-gateway.cjs WEB_PORT GATEWAY_PORT APPROVED_HOST_FILE`. Keep its host file blank until the new temporary tunnel returns a hostname. Start the Quick Tunnel only against the loopback gateway port and put that exact hostname in the private file. The gateway rejects unrelated hosts and routes, requires same-origin writes, bounds upload bodies, and sets Secure on session cookies. Public self-registration stays closed; use the separately seeded accounts. Use `python3 scripts/demo/verify-publication.py https://EXACT-APPROVED-HOST PRIVATE_DEMO_DIRECTORY` with the private account fixtures to exercise HTTPS upload, independent review and publication, simulated order, download, and cross-account denial. This acceptance test creates a demo listing and order. Never point the gateway at production or expose the raw API or database. Stop public access by terminating the dedicated cloudflared process. The separate read-only tunnel stays independent.

### Engineering product operational acceptance follow-up

Use a disposable Kubernetes cluster with isolated kubeconfig, an Argo CD test application, and a runnable digest-pinned Helm image to exercise live readiness, failure diagnostics and rollback. Authenticated provider planning requires a separately scoped nonproduction reader. Continue using the local ZIPs for acceptance without replacing any published artifact.

### Infrastructure product candidates follow-up

Validate the packaged Azure-specific AKS root in a separately approved sandbox. Confirm capacity, IAM, private routing, workload identity and Helm rollout before offering the kit with live acceptance. Complete cloud-specific AWS/GCP infrastructure and hosted promotion pipelines before advertising them.

### Commercial suite v1.4.0 external acceptance

Use the v1.4.0 package matrix to schedule isolated CI and cluster acceptance. Validate Azure backend access, environment-scoped OIDC, saved-plan approvals, live Argo reconciliation, Kubernetes/Helm rollouts, and monitored alert delivery before assigning production-ready status.

### v2.0.0 external acceptance

Exercise hosted OIDC, AKS private connectivity, Argo controller sync and recovery, and live workload rollouts on separately approved disposable infrastructure. Verify external notification endpoints and customer key custody independently of local acceptance results.

### v2.1.0 external acceptance

Use the packaged acceptance scripts in an isolated Kubernetes runtime with two approved image digests, a disposable Argo CD project and a namespace-scoped diagnostics identity. Azure OIDC and AKS provisioning still need an authorized nonproduction subscription, isolated backend, and protected CI environments.

### v3.0.0 external integration acceptance

Use a real isolated Kubernetes runtime with reviewed images and disposable Argo CD credentials. Use a separately authorized Azure sandbox group, dedicated state backend and protected OIDC deployment environment to complete cloud acceptance.

### Marketplace launch acceptance follow-up

Reuse the v3.0.0 archives and the isolated API customer report. Remaining launch gates are browser acceptance, independent reviewer/publisher acceptance, an explicitly authorized Azure sandbox with protected OIDC and backend, and real private Kubernetes/Argo rollouts. Keep simulated checkout and the existing public preview unchanged until launch is authorized.

### ClamAV production validation follow-up

Install the marketplace chart with an owner-approved immutable ClamAV image digest in an authorized cluster with at least 4 GiB scanner memory and an enforcing NetworkPolicy CNI. Verify signature updates, scan a harmless known-clean package and a controlled EICAR test package, and confirm upload rejection before storage on detection or scanner outage. Then exercise independent review, publication, and authorized download with the recorded hash-bound evidence. No live scanner or production rollout has yet been performed.
