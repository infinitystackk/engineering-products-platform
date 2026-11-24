# Demo Guide — Localhost Development

## IaC configuration generation

Open **Infrastructure as Code** in the console to select Azure, AWS or Google Cloud and configure a development, test, staging or production network baseline. With the API running, the workspace validates the input and returns a downloadable Terraform ZIP with a file preview. Generation is offline and does not call Terraform or a provider. The generated backend file is a placeholder example; state storage must be separately bootstrapped. Terraform CLI validation and plan/apply are not performed. See [Infrastructure Factory scope](infrastructure/terraform/INFRASTRUCTURE_FACTORY.md).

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

## Historical verification and known limitations (superseded by the update below)

- Frontend CI passed typecheck, production build and Playwright on PR #9 commit `ed55f95a3adb532efcd2cceb480585d2591d0115` ([run 42232693229](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42232693229)).
- Integrated CI run [42235332198](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42235332198): API/PostgreSQL migration and test job passed; worker build/test job passed; Compose smoke failed. API readiness and the seeded catalogue API both passed, but the homepage rendered the API-error empty state.
- A follow-up adds a direct Node fetch from inside the web container to `http://api:8080`, checks both filtered/unfiltered catalogue endpoints, and logs storefront API fetch exceptions. Its workflow runs [42236705796](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42236705796) and [42236706292](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42236706292) were pending at the last check; do not assume a result.
- The EF initial `__EFMigrationsHistory` relation-not-found log is followed by successful migrations, seeding, and a visible history table in the diagnostic output. It is not the proven cause of the homepage failure.
- No local Compose stack or browser walkthrough has been executed in this environment. The localhost URLs are documented instructions, not confirmed live endpoints.

The storefront currently has a read-only catalogue and portfolio. Product detail pages, customer accounts, cart, checkout, order history, and secure customer downloads are not implemented. Console workspace operations are browser-local simulations; no real cloud, cluster, model-provider, pipeline execution, or payment action is connected.

## Credentials and security

No passwords or tokens are documented. Do not use the placeholder password outside isolated local development. No production login/payment credentials exist in the demo. Keep secrets in local ignored `.env` or approved secret managers, never in tracked files.

## Current account and catalogue capabilities — 2026-11-25

- `/account` offers Development-only registration/login and sign-out through same-origin BFF routes. Passwords are hashed by ASP.NET Identity; signed short-lived JWTs are held in HTTP-only cookies. Production local-password endpoints return 503 until OIDC is configured.
- Signed-in tenant administrators can create, update and archive persisted projects/environments from the console. A different tenant receives 404 for another tenant's project IDs.
- `/catalogue` supports published-only search, category, currency, sorting and pagination. Product detail pages show current release metadata and SHA-256 evidence.
- The workspace console's nine product cards still contain sample data and simulated actions except the wired IaC package generator. This is visibly demo behavior, not a live operational integration.
- Customer account recovery, invitations, OIDC/SSO, cart/checkout, payments, orders, entitlements, package quarantine/approval, and customer downloads are not implemented. No successful payment is simulated.

## About experience — 2026-11-25

The public `/about` page presents the platform's May 2023 starting point, the owner-supplied figures of 1M+ downloads and 100+ services delivered, and its unified ecosystem mission and vision. AI and automation capabilities are explicitly framed as a direction under development; the page links to the actual `/catalogue` route. Motion is CSS-only, restrained, and disabled when reduced motion is requested. The local Playwright browser could not be extracted on this host, so responsive browser verification remains pending.

## Verification update — 2026-11-06

The integrated demo fix is merged to `develop` at `09c66d414d0430f142f53d7e19083f7c1b788d87`. The API allowlist now accepts internal Compose host `api`, resolving the storefront fetch's HTTP 400. Passing PR-head runs are frontend/Playwright [42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484) and integrated API/PostgreSQL, Compose smoke and worker [42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418); duplicate run [42244051266](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244051266) also passed. They verify the seeded product in the web-container fetch and server-rendered home, plus all nine workspace routes.

Run `make setup`, replace the local `.env` placeholder with a unique local-only PostgreSQL password, then run `docker compose config --quiet`, `make demo-up`, and `make demo-ps`. This host has no Docker executable, so no local Compose run is claimed. Stop with `make demo-down` to preserve the database volume. The storefront is read-only; customer accounts, cart, checkout, payments, orders and customer downloads are not implemented.
