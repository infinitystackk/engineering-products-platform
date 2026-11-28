# Testing Guide

## API and database

API tests require PostgreSQL and `ConnectionStrings__Postgres`:

```sh
dotnet tool restore
dotnet ef database update --project services/api/EngineeringProducts.Api/EngineeringProducts.Api.csproj
dotnet test services/api/EngineeringProducts.Api.Tests/EngineeringProducts.Api.Tests.csproj
dotnet build services/product-factory/EngineeringProducts.ProductFactory.Worker/EngineeringProducts.ProductFactory.Worker.csproj
```

Never point tests at a user or production database. Use an isolated disposable database. Tests cover identity, tenant isolation, plan/manifest validation, marketplace review, owner package upload, package integrity, and the Development commerce boundary.

## Web

```sh
cd apps/web
npm ci
npm run lint
npm run build
npm run test:e2e
```

Playwright E2E requires Chromium and the local API configuration. E2E coverage is incomplete; a successful build is not browser verification.

## Existing products

Run each package's unit tests without rebuilding or overwriting package artifacts:

```sh
python3 -m unittest discover -s products/product-factory/issue-triage-cli/tests
python3 -m unittest discover -s products/security/credential-tripwire/tests
python3 -m unittest discover -s products/devops/image-baseline-guard/tests
python3 -m unittest discover -s products/observability/service-readiness-probe/tests
python3 -m unittest discover -s products/devops/env-contract-auditor/tests
```

`products/package_delivery.py` rebuilds distributable ZIPs; run it only when intentionally releasing package changes. The worker `--verify-delivery-candidates` command is read-only and checks existing checksums, metadata, archives, and required docs.

## Evidence rules

Report the exact command and result. A build does not prove external connectivity, a migration applied to an application database, security scanning, production readiness, or browser behavior.
