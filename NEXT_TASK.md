# Next Task

## Objective
Begin Phase 4 backend foundation beyond the minimal HTTP host.

## Tasks
1. Add an API test project and cover service info and health behavior.
2. Add EF Core PostgreSQL provider and configuration.
3. Add a database health check and readiness endpoint that verifies connectivity.
4. Introduce the first migration and a safe local migration workflow.
5. Establish module boundaries for Catalogue and Product Registry without premature abstractions.
6. Extend CI to run API tests and migration validation.
7. Update status with actual build, test, and migration results.

## Acceptance criteria
- CI builds the API and runs automated tests.
- PostgreSQL integration tests use disposable CI resources.
- Secrets remain external to source control.
- API readiness reflects database connectivity, while liveness remains independent.
- No payment or production deployment capability is activated.
