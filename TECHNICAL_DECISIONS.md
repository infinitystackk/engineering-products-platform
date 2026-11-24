# Technical Decisions and Constraints

## IaC factory boundary

The current IaC factory generates a reviewable network-baseline Terraform package for Azure, AWS and GCP. It performs input validation only and does not run Terraform, access credentials, bootstrap state, estimate cost, or deploy resources. The catalogue must identify unsupported services as planned; plan validation is allowlisted to resources actually represented by modules. See [Infrastructure Factory scope](infrastructure/terraform/INFRASTRUCTURE_FACTORY.md).

This handover captures decisions in `DECISIONS.md`, `AGENTS.md`, `FRONTEND_DEMO_PLAN.md` and current implementation. Do not silently reverse accepted choices.

## Accepted architectural decisions

1. **Modular monolith first.** Keep one logically modular platform application and explicit domain boundaries. Split deployables only with evidence and a recorded decision.
2. **Prefer free/open-source tooling initially.** Keep development local and avoid recurring paid services unless owner approves.
3. **Payments sandbox-only.** Do not enable live payments without explicit owner approval.
4. **Treat product build inputs as untrusted.** Enforce allowlists, timeouts, isolated environments, no production credentials, archive safety checks and release evidence.
5. **Frontend-first demo.** Complete and verify the integrated localhost UI before broadening backend/cloud product scope.
6. **Demo behavior must be explicit.** Local sample data and simulated actions must not be presented as live operational integrations.

## Current framework and library choices

- Next.js 15.5.28 App Router, React 19.1.1, TypeScript 5.9.3.
- Plain CSS design tokens/components in `globals.css`; inline SVG sparkline graphics. Avoid adding a chart/UI dependency without a concrete need.
- Playwright 1.56.1 for E2E.
- ASP.NET Core .NET 10 minimal APIs; EF Core 10.0.13; Npgsql 10.0.3; PostgreSQL 16.
- Separate .NET Product Factory worker for deterministic ZIP generation.
- Docker Compose for local integrated services.
- Terraform modules for Azure/AWS/GCP; GitHub Actions plus Azure DevOps templates; PowerShell automation/Pester.

## Frontend conventions

- Route files should remain thin App Router entrypoints; share UI in `EngineeringConsole`.
- Product IDs are lower-case slugs and typed in `demo-data.ts`.
- Reuse product metadata, chart series, environments, projects and activity fixtures.
- Shared demo state is React state, persisted after hydration to localStorage key `engineering-platform-demo-v1`.
- Keep external service adapters separate from demo state; do not simulate network responses as if live.
- Keep keyboard accessibility, visible focus, responsive behavior and reduced-motion support.
- Fix route resolution explicitly: static `/console/products` page must exist in addition to dynamic `[slug]`.
- Add tests for all navigation and action behavior; tests should verify accessible labels and observable state, not implementation-only selectors where possible.

## Backend conventions

- Keep API modules grouped by domain (Catalogue, Products/Product Factory, DevOps, IaC).
- Use explicit DTO/contracts, validators, dependency injection and ProblemDetails.
- PostgreSQL access through EF Core `PlatformDbContext`; migrations are source-controlled.
- Health endpoints distinguish liveness from database readiness.
- Product package inspection verifies hashes and rejects unsafe archive paths/links/special entries with resource bounds.
- API currently has no runtime OIDC, tenant membership, RBAC or audit implementation. Security docs are a blueprint/backlog, not active middleware.

## CI/CD conventions

- GitHub Actions workflows use least privilege where currently configured, concurrency cancellation, and pinned checkout action SHA.
- Frontend workflow uses Node 22, typecheck, production build, Chromium install and Playwright.
- Compose workflow runs PostgreSQL migrations/API tests, worker validation, integrated stack smoke.
- Terraform and PowerShell validation workflows exist; see `.github/workflows/`.
- Azure DevOps pipeline template is staged/gated; no configured OIDC service connection or protected cloud deployment is verified.
- Use environment variables and secret-manager references. Never hardcode credentials, production tenant IDs, cloud account IDs or tokens.
- CI green is required on the exact latest commit before a milestone is marked complete.

## Decisions not to reverse without justification

- Modular monolith over premature microservices.
- Next.js/React/TypeScript frontend and .NET API/worker.
- PostgreSQL as primary relational store.
- Deterministic package builds and schema-versioned product manifests.
- Demo actions remain local/simulated until real APIs and security are implemented.
- No paid cloud provisioning, production deployment or live payments without explicit approval.
- Keep `main` and `develop`; preserve feature branches while PRs are open.

## Deferred decisions

- OIDC provider selection and issuer/audience/client registration.
- Tenant/org/project membership schema and RBAC permission matrix.
- Artifact object storage and quarantine/promotion model.
- Payment provider and webhook signature/idempotency contract.
- Production cloud state backends and per-environment account/subscription/project mapping.
- Real ArgoCD, Helm, Kubernetes, observability and AI-provider adapters.
- Whether/when to split modular monolith into separately deployed services.

Document each accepted change in `DECISIONS.md` with context, decision and consequences.

## Runtime host filtering — 2026-11-06

API `AllowedHosts` explicitly permits `localhost`, `127.0.0.1`, and Compose host `api`. This preserves host filtering while allowing the web service's server-side catalogue request; wildcard acceptance is not needed. The prior smoke returned ASP.NET's invalid-host HTTP 400 because `api` was missing. The corrected behavior passed the integrated Compose workflow on PR #9 source commit `22bb405387e16d1d6fc1694334dd0fc82e80a34b`.

The web dependency tree overrides transitive PostCSS to patched version 8.5.23 and commits the npm lockfile; `npm audit` returned zero advisories.
