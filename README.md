# Engineering Products Platform

A modular-monolith marketplace for downloadable engineering products, supported by a Product Factory for validation, testing, deterministic packaging, and release evidence.

## Product scope

Initial categories: Cloud Engineering, Infrastructure as Code, DevOps/CI/CD, Docker/Kubernetes, GitOps/Platform Engineering, MLOps, AIOps, and LLMOps/AI Engineering.

Products are versioned packages containing source, documentation, configuration, tests, examples, licensing, and release metadata. Payment activation remains a separate business decision and is not implemented.

## Architecture direction

- Storefront and administration: Next.js, React, TypeScript (planned).
- Platform API: ASP.NET Core, C#, Entity Framework Core.
- Data: PostgreSQL.
- Product Factory: Python orchestration (planned) and an isolated .NET deterministic package worker.
- Product source: `products/`, organized by category.
- Shared contracts and schemas: `shared/`.
- Local infrastructure and delivery: Docker, Docker Compose, GitHub Actions, and a pinned multi-cloud Terraform implementation under `infrastructure/terraform/multi-cloud`.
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

After starting the integrated stack, open http://localhost:3000/console. Clone with `--recurse-submodules` or run `git submodule update --init --recursive` to retrieve the multi-cloud Terraform source.

## Getting started

Prerequisites: Git, Docker Engine with Compose v2, .NET 10 SDK, and GNU Make (optional).

1. Run `make setup`.
2. Edit `.env` and set a unique local-only PostgreSQL password.
3. Run `make db-up` and verify with `make db-ps`.
4. Run the API with `dotnet run --project services/api/EngineeringProducts.Api`.
5. Build the package worker with `dotnet build services/product-factory/EngineeringProducts.ProductFactory.Worker`.

See [development guidance](docs/development/README.md) and [Product Factory usage](services/product-factory/README.md).

## Project status

The API, PostgreSQL persistence, Product Registry, read-only Catalogue, manifest validation, package inspection, and deterministic ZIP packaging foundations are implemented on feature branches. Check [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md) for the verified state. Storefront, autonomous generation, artifact persistence, payments, secure downloads, and production deployment remain incomplete.
