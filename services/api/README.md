# Platform API

## Current implementation
A minimal ASP.NET Core 10 API foundation is provided in `EngineeringProducts.Api/`:
- `GET /`: service identity response.
- `GET /health`: process health endpoint.
- Problem Details exception handling.
- Built-in structured logging defaults.
- Multi-stage, non-root container image.

## Local run
Install the .NET 10 SDK, then run:

```sh
dotnet run --project services/api/EngineeringProducts.Api
```

The default development URL is printed by ASP.NET Core. Check `/health` on that URL.

## Architecture evolution
Keep transport endpoints thin. Add application use cases and domain modules as separate projects only when there is real business logic to isolate. PostgreSQL/EF Core, migrations, authentication, and module implementations are not yet configured.
