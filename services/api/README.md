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
- Development-only local password registration/login plus configurable OIDC authorization-code sign-in with PKCE, issuer/subject identity mapping, verified-email checks, short-lived HTTP-only signed sessions and tenant-scoped admin roles. A real IdP registration and end-to-end production verification are still required; account recovery, MFA and session revocation are not implemented.
- Tenant-scoped project and environment APIs with validated slugs/tiers, persisted lifecycle state, archive operations and audit events. Every request derives tenant scope from the authenticated session; tenant IDs supplied by clients are not accepted.

Migrations create the `catalogue`, `product_registry`, `platform_identity` and `platform_workspace` schemas. Catalogue reads are public; identity self-service and `/api/workspaces/*` require a valid session cookie and tenant-admin role. Local registration/login is available only as development functionality; see [identity security scope](../../docs/security/IDENTITY_OIDC_RBAC.md).

Workspace routes currently support project list/detail/create/update/archive and environment list/create/update/archive under `/api/workspaces/projects`. Project and environment records are isolated by tenant and project ownership. A cross-tenant project ID returns 404, avoiding object-existence disclosure.

The Next.js console uses the same-origin `/api/workspaces/*` BFF allowlist for authenticated project/environment selection and create/archive interactions. Signed-out visitors see the clearly labeled demo context and can open `/account` to sign in; the account cookie is forwarded only to the allowlisted workspace routes.

The Development API creates a random ephemeral session-signing key if none is configured. This is safe for localhost exploration and invalidates sessions on API restart. Production requires `Authentication:Jwt:SigningKey` from a secret store. OIDC configuration and exact IdP registration requirements are documented in [identity security scope](../../docs/security/IDENTITY_OIDC_RBAC.md); no provider or public callback host is assumed.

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
