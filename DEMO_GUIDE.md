# Demo Guide — Localhost Development

## Multi-cloud Infrastructure Factory

Open **Infrastructure as Code** in the engineering console at http://localhost:3000/console/products/iac. Select Azure, AWS or Google Cloud, choose an environment and supported region, and enter a project slug plus a private network/subnet CIDR. Generate the network-baseline Terraform ZIP, inspect the file preview and SHA-256 digest, then download the package.

The factory is configuration-only: generation is performed offline by the API. It does not call cloud APIs, run Terraform, create remote state storage, execute a plan, request/execute an approval, apply or destroy resources. The backend file is an example with placeholders; bootstrap and secure the backend separately. Run Terraform CLI validation and a protected plan in an isolated review environment before any real use. Only network-baseline is implemented; other catalogue entries are planned. See [Infrastructure Factory scope](infrastructure/terraform/INFRASTRUCTURE_FACTORY.md).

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

## Validate and start integrated demo

```sh
make demo-config
make demo-up
make demo-ps
```

`make demo-config` validates the merged base and demo Compose files before startup. The API and storefront ports bind to loopback by default; set `API_HOST_BIND` or `WEB_HOST_BIND` explicitly only if you intend to expose the demo on another interface.

Expected URLs (intended endpoints; **not confirmed running during handover**):
- Storefront: http://localhost:3000/
- Engineering console: http://localhost:3000/console
- Product catalogue: http://localhost:3000/console/products (static route added on PR #9; awaiting latest Compose smoke verification)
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
make setup
make compose-config
make demo-config
make db-up       # starts only PostgreSQL
make db-ps
make db-shell    # uses the container's configured database/user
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

## Historical verification and known limitations (superseded by the update below)

- Frontend CI passed typecheck, production build and Playwright on PR #9 commit `ed55f95a3adb532efcd2cceb480585d2591d0115` ([run 42232693229](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42232693229)).
- Integrated CI run [42235332198](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42235332198): API/PostgreSQL migration and test job passed; worker build/test job passed; Compose smoke failed. API readiness and the seeded catalogue API both passed, but the homepage rendered the API-error empty state.
- A follow-up adds a direct Node fetch from inside the web container to `http://api:8080`, checks both filtered/unfiltered catalogue endpoints, and logs storefront API fetch exceptions. Its workflow runs [42236705796](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42236705796) and [42236706292](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42236706292) were pending at the last check; do not assume a result.
- The EF initial `__EFMigrationsHistory` relation-not-found log is followed by successful migrations, seeding, and a visible history table in the diagnostic output. It is not the proven cause of the homepage failure.
- No local Compose stack or browser walkthrough has been executed in this environment. The localhost URLs are documented instructions, not confirmed live endpoints.

The storefront currently has a read-only catalogue and portfolio. Product detail pages, customer accounts, cart, checkout, order history, and secure customer downloads are not implemented. Console workspace operations are browser-local simulations; no real cloud, cluster, model-provider, pipeline execution, or payment action is connected.

## Credentials and security

No passwords or tokens are documented. Do not use the placeholder password outside isolated local development. No production login/payment credentials exist in the demo. Keep secrets in local ignored `.env` or approved secret managers, never in tracked files.

## Verification update — 2026-11-06

The integrated demo fix is merged to `develop` at `09c66d414d0430f142f53d7e19083f7c1b788d87`. The API allowlist now accepts internal Compose host `api`, resolving the storefront fetch's HTTP 400. Passing PR-head runs are frontend/Playwright [42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484) and integrated API/PostgreSQL, Compose smoke and worker [42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418); duplicate run [42244051266](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244051266) also passed. They verify the seeded product in the web-container fetch and server-rendered home, plus all nine workspace routes.

Run `make setup`, replace the local `.env` placeholder with a unique local-only PostgreSQL password, then run `docker compose config --quiet`, `make demo-up`, and `make demo-ps`. This host has no Docker executable, so no local Compose run is claimed. Stop with `make demo-down` to preserve the database volume. The storefront is read-only; customer accounts, cart, checkout, payments, orders and customer downloads are not implemented.
