# PostgreSQL and EF Core migrations

## Local setup

1. Copy the environment template and set a strong local-only PostgreSQL password:

   `make setup`

2. Start PostgreSQL and wait for its health check:

   `make db-up`

3. Export the connection string in the current shell. Use the same database, username, and password values as your local `.env` file:

   ```sh
   export ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=engineering_products;Username=app;Password=replace-with-your-local-password"
   ```

4. Restore the pinned EF CLI tool and apply migrations:

   `make db-migrate`

5. Run API integration tests against the reachable PostgreSQL instance:

   `make api-test`

## Migration safety

- Migrations are applied explicitly; the API does not mutate the database schema automatically at startup.
- Do not run `docker compose down -v` for routine shutdown. It deletes the local database volume.
- Do not commit `.env`, connection strings, or real credentials.
- Review generated migration SQL before applying changes to shared or production databases.
- Production migration execution and deployment require a separate operational approval.

## Health endpoints

- `GET /health/live` checks only that the API process is running.
- `GET /health/ready` checks that the configured PostgreSQL database accepts connections.
- Readiness returns HTTP 503 when the database connection string is absent or the database cannot be reached.

## Initial database boundaries

The first migration creates empty `catalogue` and `product_registry` PostgreSQL schemas. Domain tables will be added in later, reviewed migrations.
