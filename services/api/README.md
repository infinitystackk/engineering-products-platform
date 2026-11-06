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
- Development account registration/login with password hashing, short-lived HTTP-only signed sessions, tenant ownership, role claims and security audit events. Production OIDC/SSO and account recovery controls are not yet implemented.

Migrations create the `catalogue`, `product_registry` and `platform_identity` schemas. Catalogue reads are public; `/api/identity/me` and `/api/identity/tenant` require a valid session cookie. Local registration/login is available only as development functionality; see [identity security scope](../../docs/security/IDENTITY_OIDC_RBAC.md).

The Development API creates a random ephemeral session-signing key if none is configured. This is safe for localhost exploration and invalidates sessions on API restart. Production requires `Authentication:Jwt:SigningKey` from a secret store and must not use the local-password endpoints until OIDC is implemented.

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
