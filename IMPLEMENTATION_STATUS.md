# Implementation Status

Last updated: 2026-11-06
Latest inspected integration commit: 120ee0b00269fd239f245e9ae384680fe6c1c0e6

## Overall
- Current phase: storefront/API demo foundation, Product Registry/Catalogue and deterministic Product Factory worker.
- Active integration branch: develop. main remains stable.
- Current milestone: repair integrated demo CI, then consolidate the outstanding Product Factory feature chain.
- See docs/PROJECT_AUDIT.md and docs/PROJECT_SPECIFICATION.md.

## Implemented and verified in repository
- [x] Engineering standards, modular-monolith architecture, ADRs and security guidance.
- [x] PostgreSQL Compose service, ASP.NET Core 10 API and non-root API container.
- [x] EF Core 10/Npgsql persistence, explicit migrations and independent liveness/readiness probes.
- [x] Product Registry identity/version metadata and read-only Catalogue list/category/detail API.
- [x] Product Manifest v1.0 contract, JSON Schema and deterministic validation.
- [x] ZIP/TAR.GZ package inspection, digest verification, unsafe archive entry rejection and resource bounds.
- [x] Separate .NET 10 deterministic ZIP worker with sidecar manifest and reproducibility/integrity tests.
- [x] Next.js/TypeScript storefront foundation connected to Catalogue API.
- [x] Docker Compose demo profile and seeded sample catalogue workflow.
- [x] GitHub Actions API/PostgreSQL validation and demo-stack build/smoke-test job definitions.

## Latest CI evidence
Run 42219690712 on develop:
- [x] API/PostgreSQL job passed, including migrations, API tests, API image build and smoke tests.
- [ ] Demo job failed because frontend Dockerfile copies missing apps/web/public.
- [ ] npm install reported 3 vulnerabilities (2 high, 1 critical); exact advisories require investigation.
- [ ] CSS Autoprefixer compatibility warning remains.

## Not implemented or not verified
- [ ] Customer marketplace: accounts, authentication, orders, sandbox payments/webhooks, entitlements and secure downloads.
- [ ] OIDC/SSO, RBAC, tenant isolation and centralized authorization/audit.
- [ ] Product Factory templates, isolated generation, quarantine, SBOM/provenance and approval-based publishing.
- [ ] Complete workflows for MLOps, AIOps, DBOps, LLMOps, DevOps, ArgoCD, Helm, Monitoring and IaC.
- [ ] Multi-cloud adapters and multi-environment promotion.
- [ ] Azure DevOps templates, reusable secure GitHub Actions and PowerShell/Pester automation.
- [ ] Full browser E2E, security scanning gates, operational observability and production readiness.

## Safety
- No paid cloud resources or production deployments without explicit approval.
- Payments remain sandbox-only.
- Do not expose public artifact upload/download before quarantine, authorization and audit controls exist.
- Clearly label simulated integrations.
