# Next Task

## Objective
Verify the package inspection slice, then build a deterministic Product Factory generation worker in isolation.

## Tasks
1. Confirm CI passes ZIP/TAR.GZ inspection tests, existing API tests, migration validation, API container build, and smoke tests; fix failures.
2. Add deterministic package generation from a declarative product source tree (stable ordering, timestamps, permissions, and compression settings).
3. Generate a sidecar Product Manifest v1.0 containing the SHA-256 of the exact archive bytes.
4. Run the generated archive through ProductPackageInspector before it can leave the worker.
5. Keep the worker isolated from the public API process; do not execute untrusted templates or generated scripts in the API.
6. Design private quarantine storage and an explicit approval-based publishing workflow as separate future milestones.
7. Keep external upload, publishing, customer downloads, payments, and production deployment disabled until separately designed and approved.

## Acceptance criteria
- Repeated builds from the same declared source and build environment produce byte-identical archives.
- Manifest digest matches exact generated archive bytes.
- ZIP and TAR.GZ packages pass inspection; malformed, oversized, traversal, link and special-file packages fail.
- Worker tests run without production credentials or external services.
