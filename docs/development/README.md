# Development Guides

## Prerequisites

- Git.
- Docker Engine with the Docker Compose v2 plugin.
- GNU Make (optional; commands can also be run directly).
- .NET 10 SDK for API development, migrations, and tests.
- Node.js 22 and npm for frontend development.
- Internet access for initial container and package downloads.

## First-time setup

From the repository root:

1. Run `make setup`. This creates `.env` from `.env.example` only when it does not already exist.
2. Edit `.env` and replace `POSTGRES_PASSWORD` with a unique local-only password.
3. Run `make compose-config` to validate the default Compose configuration.
4. Run `make demo-config` to validate the merged integrated-demo configuration.
5. Choose either the database-only workflow or the integrated demo below.

Never commit `.env`, use the example password outside isolated local development, or paste credentials into chat.

## Database-only workflow

```sh
make db-up
make db-ps
make db-logs
make db-shell
```

- `make db-up` starts **only PostgreSQL** and waits for its health check.
- `make db-shell` reads the configured username and database from inside the PostgreSQL container, so custom `.env` values work.
- `make db-down` stops the default Compose project and preserves the named database volume.
- `make db-migrate` applies EF Core migrations from a host with the .NET 10 SDK and the `ConnectionStrings__Postgres` environment variable configured.
- `make api-test` runs the API test project and requires the .NET 10 SDK.

To intentionally discard local database data, use `docker compose down --volumes` only after confirming that the data is disposable. This is not part of normal setup or shutdown.

## Integrated demo workflow

```sh
make demo-config
make demo-up
make demo-ps
make demo-logs
```

The demo profile starts PostgreSQL, applies migrations, builds/seeds the sample Product Factory package, starts the API, and serves the Next.js storefront. Inspect service health with `make demo-ps`; inspect failures with `make demo-logs`.

Expected local URLs:

- Storefront: http://localhost:3000/
- Engineering console: http://localhost:3000/console
- Product catalogue: http://localhost:3000/console/products
- API: http://localhost:8080/
- Liveness: http://localhost:8080/health/live
- Readiness: http://localhost:8080/health/ready

The API and web ports bind to loopback by default. Override `API_HOST_BIND` or `WEB_HOST_BIND` only when intentionally exposing the local demo to another interface. PostgreSQL also binds to loopback.

Stop the demo with:

```sh
make demo-down
```

This preserves named volumes. Do not use `down --volumes` for routine shutdown.

## Direct frontend development

Start the API and database as needed. In `apps/web`:

```sh
npm install
PLATFORM_API_URL=http://localhost:8080 npm run dev
```

Open http://localhost:3000. For production build verification:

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

## Configuration and safety

The local Compose environment uses these variables:

- `POSTGRES_DB` (default `engineering_products`)
- `POSTGRES_USER` (default `app`)
- `POSTGRES_PASSWORD` (required; set a unique local-only value)
- `POSTGRES_PORT` (default `5432`)
- `API_HOST_BIND` / `API_HOST_PORT` (defaults `127.0.0.1` / `8080`)
- `WEB_HOST_BIND` / `WEB_HOST_PORT` (defaults `127.0.0.1` / `3000`)

Keep local credentials out of source control. Never reuse them in CI or production. No paid cloud resources or live payment operations are required for the local demo.
