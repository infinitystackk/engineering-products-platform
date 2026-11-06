# Engineering Products Platform

A modular-monolith marketplace for downloadable engineering products, supported by an automated Product Factory for validation, testing, packaging and release evidence.

## Architecture direction

- Storefront and administration: Next.js, React and TypeScript (`apps/`).
- Platform API: ASP.NET Core and Entity Framework Core (`services/api/`).
- Product Factory: Python orchestration, with Go and .NET utilities where justified (`services/product-factory/`).
- Data: PostgreSQL.
- Product source packages: `products/`, organized by category and independently versioned.
- Shared contracts and schemas: `shared/`.
- Local infrastructure and delivery: Docker, Terraform and GitHub Actions.

Start with a modular monolith. Split deployables only when operational or scaling evidence justifies it.

## Repository workflow

- `main`: stable releases.
- `develop`: integration.
- `feature/<short-description>`: isolated implementation work.
- Use Conventional Commits and semantic versioning.
- Every milestone must build, pass relevant tests, update status documentation and be reviewed before commit.

## Status

This README describes the intended architecture. The application is not yet implemented or production-ready. The full bootstrap source and implementation plan must be published before application development begins.
