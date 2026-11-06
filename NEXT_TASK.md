# Next Task

## Objective
Complete verification of the PostgreSQL/API foundation, then establish the first Catalogue and Product Registry application boundaries.

## Tasks
1. Confirm the latest CI run passes API tests, EF migration application, container build, and liveness/readiness smoke tests; fix any failures.
2. Add minimal Catalogue and Product Registry domain/application boundaries without introducing premature abstractions.
3. Define the first versioned product manifest contract and validation rules.
4. Add persistence entities and migrations for product identity, version, status, and catalogue listing metadata.
5. Add API tests for the first read-only catalogue endpoints.
6. Update status with actual verification evidence.

## Acceptance criteria
- The API remains a modular monolith.
- Database migrations are explicit and do not run automatically at API startup.
- Readiness verifies PostgreSQL connectivity; liveness remains database-independent.
- Tests run against disposable PostgreSQL in CI.
- Secrets remain external to source control.
- No live payments or production deployment capability is activated.
