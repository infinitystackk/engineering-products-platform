# Engineering Products Platform

A modular-monolith marketplace for downloadable engineering products, supported by a Product Factory for validation, testing, deterministic packaging, and release evidence.

## Product scope

Initial categories: Cloud Engineering, Infrastructure as Code, DevOps/CI/CD, Docker/Kubernetes, GitOps/Platform Engineering, MLOps, AIOps, and LLMOps/AI Engineering.

Products are versioned packages containing source, documentation, configuration, tests, examples, licensing, and release metadata. The platform currently provides a published read-only catalogue, development-only local account registration, tenant-scoped projects/environments, deterministic package generation, and offline IaC package generation. Checkout, payment, customer entitlements, and customer downloads are not implemented.

## Architecture direction

- Storefront and console: Next.js, React, TypeScript.
- Platform API: ASP.NET Core, C#, Entity Framework Core.
- Data: PostgreSQL.
- Product Factory: separate .NET deterministic ZIP package worker plus bounded manifest/archive validation APIs.
- Product source: `products/`, organized by category.
- Shared contracts and schemas: `shared/`.
- Local infrastructure and delivery: Docker, Docker Compose, GitHub Actions.
- Observability: OpenTelemetry, structured logging, health checks.

Start with a modular monolith. Split deployables only when operational or scaling evidence justifies it.

## Repository layout

See [repository structure](docs/architecture/repository-structure.md) and [architecture overview](docs/architecture/architecture-overview.md).

## Development workflow

- `main`: stable releases.
- `develop`: integration.
- `feature/<short-description>`: isolated work.
- Use Conventional Commits and semantic versioning.
- Every milestone must build, pass relevant tests, update status documentation, and be reviewed before merge.

## Interactive frontend demo

A shared engineering console is available at `/console`, with dedicated demo workspaces for MLOps, AIOps, DBOps, LLMOps, DevOps, ArgoCD, Helm, Monitoring and IaC. The console uses deterministic fictional data and browser-local demo state; actions do not provision cloud resources or invoke external services. See [frontend demo plan](FRONTEND_DEMO_PLAN.md), [project status](PROJECT_STATUS.md) and [demo progress](DEMO_PROGRESS.md).

After starting the integrated stack, open http://localhost:3000/console.

The public site also includes a futuristic [About experience](/about) describing the platform's journey and long-term ecosystem vision. Automation and AI statements there describe direction, not capabilities currently offered by every platform module.

## Getting started

Prerequisites: Git, Docker Engine with Compose v2, .NET 10 SDK, and GNU Make (optional).

1. Run `make setup`.
2. Edit `.env` and set a unique local-only PostgreSQL password.
3. Run `make db-up` and verify with `make db-ps`.
4. Run the API with `dotnet run --project services/api/EngineeringProducts.Api`.
5. Build the package worker with `dotnet build services/product-factory/EngineeringProducts.ProductFactory.Worker`.

See [development guidance](docs/development/README.md) and [Product Factory usage](services/product-factory/README.md).

## Project status

Current implementation and verification are tracked in [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md) and the detailed [platform checklist](docs/MASTER_IMPLEMENTATION_CHECKLIST.md). The current `main` branch includes catalogue pricing/search/details, a published-package SHA-256 display, Development-only local identity, tenant-scoped workspace APIs, and offline Azure/AWS/GCP network-package generation. Public package downloads and live cloud actions are unavailable. OIDC, commerce, quarantine/review/publishing, secure downloads, several engineering workflows, and production operations remain incomplete; this repository is not production launch-ready.
