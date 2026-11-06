# Engineering Products Platform

A modular-monolith marketplace for downloadable engineering products, supported by an automated Product Factory for validation, testing, packaging, and release evidence.

## Product scope
Initial categories: Cloud Engineering, Infrastructure as Code, DevOps/CI/CD, Docker/Kubernetes, GitOps/Platform Engineering, MLOps, AIOps, and LLMOps/AI Engineering.

Products are versioned ZIP packages containing source, documentation, configuration, tests, examples, licensing, and release metadata. The initial target price is approximately USD 50; pricing and payment activation remain business decisions.

## Architecture direction
- Storefront and administration: Next.js, React, TypeScript.
- Platform API: ASP.NET Core, C#, Entity Framework Core.
- Data: PostgreSQL.
- Product Factory: Python orchestration; Go and .NET utilities where justified.
- Product source: `products/`, organized by category.
- Shared contracts and schemas: `shared/`.
- Local infrastructure and delivery: Docker, Docker Compose, GitHub Actions.
- Observability: OpenTelemetry, structured logging, health checks.

Start with a modular monolith. Split deployables only when operational or scaling evidence justifies it.

## Repository layout
See [docs/architecture/repository-structure.md](docs/architecture/repository-structure.md) for the directory ownership map and [docs/architecture/architecture-overview.md](docs/architecture/architecture-overview.md) for boundaries and dependencies.

## Development workflow
- `main`: stable releases.
- `develop`: integration.
- `feature/<short-description>`: isolated work.
- Use Conventional Commits and semantic versioning.
- Every milestone must build, pass relevant tests, update status documentation, and be reviewed before merge.

## Getting started
Prerequisites: Git, Docker Engine with Compose v2, and GNU Make (optional).\n\n1. Run `make setup`.\n2. Edit `.env` and set a unique local-only PostgreSQL password.\n3. Run `make db-up` and verify with `make db-ps`.\n4. Run the API locally with `dotnet run --project services/api/EngineeringProducts.Api` after installing the .NET 10 SDK.\n\nSee [docs/development](docs/development/README.md) for commands and safety notes. The API currently exposes only `/` and `/health`; database integration is the next backend milestone.

## Project status
The repository bootstrap and engineering standards are being established. Application features, payment integration, and production deployment are not yet implemented. See [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md).
