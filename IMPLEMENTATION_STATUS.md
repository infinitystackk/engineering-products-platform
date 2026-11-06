# Implementation Status

Last updated: 2026-11-06

## Overall
- Current phase: API foundation, Catalogue/Product Registry, and Product Factory packaging foundations.
- Current feature branch: `feature/deterministic-product-factory`.
- Deterministic Product Factory worker CI: pending for the latest branch commit.
- Production migration, deployment, payments, external uploads, publishing, and customer downloads remain approval-gated.

## Implemented foundations
- [x] Private repository, engineering standards, architecture overview, security and contribution guidance.
- [x] PostgreSQL Compose service with health check and persistent named volume.
- [x] ASP.NET Core 10 API, non-root Docker image, EF Core 10 and Npgsql.
- [x] Explicit database migration workflow and independent liveness/readiness endpoints.
- [x] Product Registry identity and versioned release metadata.
- [x] Catalogue listing metadata and read-only list/category/detail endpoints.
- [x] Product Manifest v1.0 C# contract, JSON Schema and deterministic validator.
- [x] Product package inspection for ZIP and TAR.GZ, digest verification, unsafe path/link rejection, and bounded resource limits.

## Deterministic Product Factory worker — implementation added, CI pending
- [x] Separate .NET 10 worker project; it is not hosted inside the public API process.
- [x] Declarative product build request and command-line entry point.
- [x] Deterministic ZIP creation with ordinal path ordering, normalized timestamps, and regular-file permissions.
- [x] Sidecar Product Manifest v1.0 generated from build metadata.
- [x] SHA-256 computed over exact ZIP bytes and checked by ProductPackageInspector before output is accepted.
- [x] Reject symbolic links/reparse points, device entries, unsafe paths, case-insensitive path collisions, and empty source trees.
- [x] Reject output directories located inside the source tree.
- [x] Tests for byte-identical repeated builds, digest accuracy, sorted entries, normalized timestamps, empty source, invalid request, and unsupported format.
- [x] CI updated to test API suite (including worker tests) and build the worker.
- [ ] Latest CI passes all existing migration/API checks and new worker tests.

## Worker limitations
- ZIP generation only. Inspector supports ZIP and TAR.GZ.
- Compression reproducibility across different .NET runtime versions is not guaranteed; pin compatible SDK/runtime images for cross-run comparisons.
- The worker packages trusted source trees; it does not execute source code, templates, shell commands, or autonomous generation prompts.
- Output is local only. No remote quarantine, artifact persistence, release creation, publication, upload endpoint, or customer downloads are implemented.

## Not implemented
No storefront, autonomous template/code generation, authentication/authorization, artifact persistence/quarantine, orders, payments, secure downloads, or production deployment is complete.
