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
- Configured JWT bearer validation for Product Factory commands. Set `Authentication__Authority` and `Authentication__Audience`; vendor commands require a validated `sub` and `role=vendor`, and publication requires `role=product-publisher`.
- Vendor-owned draft creation, bounded multipart ZIP ingestion, manifest/digest/archive validation, private quarantine storage, and a publisher-only release transition that updates the public catalogue.
- Forward migration `20261107100000_AddProductPublishingWorkflow` adds ownership/lifecycle and immutable release evidence fields without rewriting earlier migrations.

Product Factory write routes:
- `POST /api/product-factory/products` with `{ "slug", "name", "description" }` creates a vendor-owned draft.
- `POST /api/product-factory/products/{productId}/versions` accepts `multipart/form-data` fields `manifest` (Product Manifest JSON) and `package` (ZIP bytes). The response is `200` for validated, `400` for a persisted rejected version, `404` for a product not owned by the caller, `409` for duplicate versions, or `413` when the configured upload cap is exceeded.
- `POST /api/product-factory/products/{productId}/versions/{version}/publish` requires the publisher role, revalidates the private artifact, and then exposes release metadata in the public catalogue. Published version bytes and digest are not editable through these routes.

Product archives are never extracted or executed. The current filesystem artifact adapter is private local/demo storage, not a production object-storage or malware-scanning integration. Configure `ArtifactStorage__RootPath` on a persistent private volume. There is no artifact download endpoint yet.

The API does not automatically migrate the database at startup. Apply reviewed EF migrations separately before starting the API.

## Local run

Install the .NET 10 SDK and Docker Compose v2. Start PostgreSQL with `make db-up`, then export the connection string described in [database migrations](../../docs/development/database-migrations.md).

Run the API:

```sh
dotnet run --project services/api/EngineeringProducts.Api
```

## Tests and migrations

- `make api-test`: run API tests; endpoint tests use an isolated test-only in-memory provider and synthetic test authentication.
- `make db-migrate`: apply reviewed migrations explicitly.

Keep transport endpoints thin. Add application use cases and module boundaries as business behavior is introduced.
