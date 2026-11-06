# Implementation Status

Last updated: 2026-11-06

## Overall
- Current phase: Backend foundation, Catalogue/Product Registry, and first Product Factory package validation slice.
- Current feature branch: `feature/product-factory-ingestion`.
- Product Factory ingestion validation CI: pending for the latest branch commit.
- Production migration, deployment, payments, external uploads, publishing, and customer downloads remain approval-gated.

## Implemented foundations
- [x] Private repository, engineering standards, architecture overview, security and contribution guidance.
- [x] PostgreSQL Compose service with health check and persistent named volume.
- [x] ASP.NET Core 10 API, non-root Docker image, EF Core 10 and Npgsql.
- [x] Explicit database migration workflow and independent liveness/readiness endpoints.
- [x] Product Registry identity and versioned release metadata.
- [x] Catalogue listing metadata and read-only list/category/detail endpoints.
- [x] Product Manifest v1.0 C# contract, JSON Schema and deterministic validator.
- [x] Unique product slug and product/version database indexes.
- [x] CI for migrations, API integration tests, container build and smoke tests.

## Product Factory package validation — implemented, validation pending
- [x] Defined deterministic product package layout and sidecar manifest digest convention.
- [x] Added configurable package byte, archive entry count, per-entry and expanded-size limits.
- [x] Added bounded in-memory staging with package-size enforcement.
- [x] Added SHA-256 recomputation against exact package bytes.
- [x] Added ZIP archive inspection without extraction.
- [x] Added TAR.GZ archive inspection without extraction.
- [x] Reject absolute, drive-qualified, null-byte, dot-segment and malformed archive paths.
- [x] Reject ZIP links/special file types and TAR symbolic links, hard links and special entries.
- [x] Reject empty archives and enforce entry/resource limits.
- [x] Added tests for valid ZIP/TAR.GZ, digest mismatch, unsafe ZIP/TAR paths, empty archive, package size, entry count, expanded size and per-entry size.
- [ ] Latest CI succeeds for package inspector tests and existing API/database integration suite.

## Package validation limitations
- Validation does not extract files, execute content, malware-scan, store artifacts, create releases, or publish products.
- Default limits: 100 MiB package, 1,000 entries, 500 MiB expanded total, 100 MiB per entry.
- Current implementation stages package bytes in memory; configured package limit is capped to the MemoryStream-supported range. A future external upload flow must enforce request limits and use private quarantine storage for larger artifacts.
- No public ingestion/upload endpoint is enabled.

## Not implemented
No storefront, Product Factory execution worker, artifact persistence/quarantine, authentication/authorization, orders, payments, secure downloads, or production deployment is complete.
