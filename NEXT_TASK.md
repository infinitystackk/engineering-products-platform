# Next Task

## Objective
Complete deterministic package generation verification, then add a trusted source-template catalogue and isolated generation orchestration.

## Tasks
1. Verify latest CI passes the API, database migration, package-inspection, worker build, and reproducibility test suites; fix any failures.
2. Add versioned declarative product templates and a small approved sample product source tree.
3. Add allowlisted template selection and parameter validation; do not execute arbitrary shell commands or user-supplied scripts.
4. Add package generation provenance (template ID/version, worker version, SDK/runtime, build timestamp policy) to a separate build report without changing the manifest digest semantics.
5. Add deterministic TAR.GZ generation only if a stable implementation and tests are justified.
6. Design private quarantine storage and an explicit approval-based publishing workflow as separate future milestones.
7. Keep external upload, publishing, customer downloads, payments, and production deployment disabled until separately designed and approved.

## Acceptance criteria
- Same source bytes, build request, and pinned worker environment produce byte-identical archives.
- Sidecar manifest digest matches exact archive bytes and passes ProductPackageInspector.
- Unsafe source entries and invalid requests fail before output is accepted.
- Worker tests run without production credentials or external services.
- No public upload, release publishing, or customer download capability is introduced.
