# Development Guides

## Prerequisites
- Git.
- Docker Engine with the Docker Compose v2 plugin.
- GNU Make (optional; commands can also be run with Docker Compose directly).

Application SDK prerequisites will be documented when the .NET and Node.js projects are introduced.

## First-time setup
1. Clone the private repository.
2. Run `make setup` (or copy `.env.example` to `.env`).
3. Edit `.env` and set a unique local-only PostgreSQL password.
4. Run `make db-up`.
5. Confirm health with `docker compose ps`.

## Database commands
- `make db-up`: start PostgreSQL and wait for its health check.
- `make db-down`: stop services but preserve the named data volume.
- `make db-logs`: follow database logs.
- `make db-ps`: inspect service state.
- `make db-shell`: open a PostgreSQL shell.
- `make compose-config`: validate Compose interpolation and configuration.

To intentionally discard local database data, use `docker compose down --volumes` only after confirming the data is disposable.

## Configuration
The Compose service binds PostgreSQL to loopback only. Do not expose local development databases to public interfaces. Never reuse local credentials in CI or production.
