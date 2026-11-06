# Next Task

## Objective
Verify the first Catalogue and Product Registry slice, then add a controlled Product Factory ingestion workflow.

## Tasks
1. Confirm CI passes the new migration, manifest tests, database-backed catalogue API tests, API container build, and smoke tests; fix any failures.
2. Add seed/test fixtures that exercise a published product and release through the public catalogue query.
3. Define Product Factory package output layout and deterministic build metadata.
4. Add artifact ingestion validation: manifest/schema validation, SHA-256 recomputation, archive path traversal checks, and package size limits.
5. Introduce a storage abstraction only when the first local artifact-storage adapter is implemented.
6. Keep upload, publishing, downloads, authentication, payments, and production deployment disabled until their separate design and approval.

## Acceptance criteria
- Catalogue returns only published listings with published releases.
- Product slug and product/version uniqueness are enforced by PostgreSQL.
- Product manifest v1.0 is versioned and validated.
- Artifact digests are verified against bytes before a future release can be published.
- Tests use disposable PostgreSQL and no production credentials.
