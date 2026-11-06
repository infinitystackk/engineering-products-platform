# Next Task

## Objective
Run the local foundation and verify it before introducing database persistence.

## Required checks
1. Install/confirm Docker Engine and Docker Compose v2.
2. Copy `.env.example` to `.env` and set a unique local-only password.
3. Run `docker compose config --quiet`.
4. Run `docker compose up -d --wait` and verify `pg_isready`.
5. Install/confirm .NET 10 SDK.
6. Run `dotnet build services/api/EngineeringProducts.Api/EngineeringProducts.Api.csproj`.
7. Run the API and verify `GET /` and `GET /health`.
8. Add automated API tests and then EF Core/PostgreSQL persistence with migrations.
9. Update this file and `IMPLEMENTATION_STATUS.md` with actual command output.

## Guardrails
- Do not commit a real `.env`.
- Do not run destructive volume deletion against valuable local data.
- Do not claim runtime checks passed unless executed.
- Keep production deployment and live payments approval-gated.
