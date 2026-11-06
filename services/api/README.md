# Platform API

## Current implementation

The ASP.NET Core 10 API in `EngineeringProducts.Api/` currently provides:
- `GET /`: service identity response.
- `GET /health/live`: process liveness; independent of PostgreSQL.
- `GET /health/ready`: readiness backed by PostgreSQL connectivity.
- EF Core 10 with the Npgsql provider.
- Environment-based database connection configuration.
- Explicit EF Core migrations; the API does not migrate the database at startup.
- Problem Details exception handling and a non-root multi-stage container image.

The initial migration creates the empty `catalogue` and `product_registry` schemas. Domain entities and business endpoints are not implemented yet.

## Local run

Install the .NET 10 SDK and Docker Compose v2. Start PostgreSQL with `make db-up`, then export the connection string described in [database migrations](../../docs/development/database-migrations.md).

Run the API:

```sh
dotnet run --project services/api/EngineeringProducts.Api
```

## Tests and migrations

- `make api-test`: run API integration tests (requires PostgreSQL and `ConnectionStrings__Postgres`).
- `make db-migrate`: apply reviewed migrations explicitly.

Keep transport endpoints thin. Add application use cases and module boundaries as business behavior is introduced.
