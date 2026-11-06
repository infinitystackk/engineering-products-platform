# Demo Guide — Localhost Development

## Prerequisites

- Git
- Docker Engine with Docker Compose v2
- GNU Make (optional but convenient)
- For direct frontend development: Node.js 22 and npm
- For direct API/test development: .NET 10 SDK
- Internet access for initial container/npm/NuGet image and package pulls

## Configure local environment

From repository root:

```sh
make setup
```

Edit `.env` and replace `POSTGRES_PASSWORD` with a unique local-only value. Do not commit `.env` or paste credentials into chat. `.env.example` values are placeholders only.

The Compose setup consumes:
- `POSTGRES_DB` (default `engineering_products`)
- `POSTGRES_USER` (default `app`)
- `POSTGRES_PASSWORD` (required by Compose)
- `POSTGRES_PORT` (default `5432`)
- API connection string is constructed from the PostgreSQL variables in Compose.
- Frontend uses `PLATFORM_API_URL=http://api:8080` inside the demo network.

## Start integrated demo

```sh
make demo-up
make demo-ps
```

Expected URLs (intended endpoints; **not confirmed running during handover**):
- Storefront: http://localhost:3000/
- Engineering console: http://localhost:3000/console
- Product catalogue: http://localhost:3000/console/products (route is currently missing and is the next fix)
- API: http://localhost:8080/
- Liveness: http://localhost:8080/health/live
- Readiness: http://localhost:8080/health/ready

Demo profile starts PostgreSQL, applies EF migrations, builds/seeds the sample cloud foundation package and catalogue entry, starts the API, and serves Next.js. The sample artifact is generated under `artifacts/demo` in the Compose container mount.

## Stop and inspect

```sh
make demo-logs
make demo-ps
make demo-down
```

`make demo-down` preserves the PostgreSQL volume. Do not use `docker compose down -v` unless intentionally deleting all local database data.

Other useful commands:

```sh
make help
make compose-config
make db-up
make db-ps
make api-test
```

## Direct frontend development

Start API separately if storefront catalogue data is needed. In `apps/web`:

```sh
npm install
# Set PLATFORM_API_URL=http://localhost:8080 in the local shell if needed.
npm run dev
```

Open http://localhost:3000. The package script binds to 0.0.0.0. For production build verification:

```sh
npm run lint
npm run build
npm run start
```

Browser tests use a separate dev server on port 3100:

```sh
npx playwright install chromium
npm run test:e2e
```

## Demo modules and workflows

- Overview: operational metrics, environment status, trends, product shortcuts and activity.
- MLOps: illustrative model registry and simulated training/evaluation action.
- AIOps: sample incident inventory and simulated incident action.
- DBOps: sample database inventory/health/capacity.
- LLMOps: provider/cost sample table and local prompt draft/evaluation simulation.
- DevOps: sample pipeline run inventory and simulated pipeline/release action.
- ArgoCD: sample application sync/health inventory and simulated sync action.
- Helm: sample chart/release inventory and simulated release action.
- Monitoring: sample service telemetry and local log filtering.
- IaC: sample plans and Azure/AWS/GCP selector; no cloud resources are created.
- Deployments, Workflows, Activity, Integrations and Settings: shared demo views.
- Command palette: Ctrl/Cmd+K.
- Browser local demo state key: `engineering-platform-demo-v1`.

There are no demo credentials. The console is not authenticated. All product workspace operations and integration status displays are sample/local simulations. GitHub connector row is informational/read-only demo text, not proof of a live connector session.

## Current known demo issues

- `/console/products` does not have a static App Router page; it currently resolves through `[slug]` and renders the unknown-module view. Fix this before demoing catalogue search/filter.
- Latest frontend CI: typecheck and production build passed; Playwright failed (4 passed, 2 failed) due to command-palette accessible-name mismatch and missing product index route.
- Latest integrated Compose smoke job failed. API/PostgreSQL tests and worker build passed. Compose logs show EF `__EFMigrationsHistory` relation-not-found during smoke/startup path despite migration/seed logs; root cause is unconfirmed.
- Localhost was not started or browser-tested during handover. URLs above are intended, not verified live.

## Credentials and security

No passwords or tokens are documented. Do not use the placeholder password outside isolated local development. No production login/payment credentials exist in the demo. Keep secrets in local ignored `.env` or approved secret managers, never in tracked files.
