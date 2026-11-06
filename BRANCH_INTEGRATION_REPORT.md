# Branch Integration Report

Audit date: 2026-11-06
Repository: https://github.com/Ravi-kumar532/engineering-products-platform
Audit performed against GitHub remote refs; no local checkout was available.

## Executive status

**Integration is not complete. Do not merge PR #6 or delete feature branches.** The repository has substantial divergent history between main, develop, and the catalogue/Product Factory feature branches. PR #9 frontend verification has passed on an earlier commit, but its latest diagnostic follow-up is still running CI. The integrated Compose smoke test has not passed.

## Current remote branches

- main
- develop
- feature/api-persistence-foundation
- feature/catalogue-product-registry
- feature/deterministic-product-factory
- feature/docker-postgres-foundation
- feature/product-factory-ingestion
- fix/demo-stabilization

No branch was deleted.

## Pull request state

| PR | Scope | Remote state | Action |
|---|---|---|---|
| #4 | Catalogue Product Registry | Open; targets develop | Preserve; requires history-aware integration |
| #5 | Product Factory ingestion and archive inspection | Open; targets develop | Preserve; requires history-aware integration |
| #6 | develop to main | Open | Do not merge until histories and develop CI are reconciled |
| #8 | Deterministic Product Factory worker | Closed | Worker changes are on feature/product-factory-ingestion; develop integration not verified |
| #9 | Frontend/demo stabilization | Open; targets develop | Preserve; frontend passed; Compose diagnostic rerun pending |

PR #8's closed status does not prove the worker is in develop. PR #9's changes remain isolated on fix/demo-stabilization until merged.

## Ancestry and divergence

Remote comparison against develop at 423d2bd57577d485c8ab31b2d57eb04ce0545fa0 reported:

| Ref | Comparison | Ahead | Behind |
|---|---:|---:|---:|
| main | diverged | 20 | 153 |
| feature/api-persistence-foundation | diverged | 19 | 153 |
| feature/catalogue-product-registry | diverged | 56 | 153 |
| feature/deterministic-product-factory | diverged | 81 | 153 |
| feature/docker-postgres-foundation | diverged | 28 | 153 |
| feature/product-factory-ingestion | diverged | 82 | 153 |
| fix/demo-stabilization (at audit before latest docs) | ahead | 16 | 0 |

The reported common ancestor for these older branches was 8563be175bf8baf510e59e168b505247e610db0d. PR #9 was based directly on develop at 423d2bd57577d485c8ab31b2d57eb04ce0545fa0; its follow-up branch head is 4c75ff444f630a72df6be5dec94b409024ff4f27 before the documentation commits.

These counts are evidence of divergence, not a substitute for commit-by-commit review. Do not merge the feature branches wholesale or overwrite develop with their snapshots. The feature branches must be reviewed for unique commits and merged/cherry-picked in a local Git checkout while preserving merge ancestry and resolving individual conflicts.

## CI evidence

- Frontend run 42232693229 on PR #9 source commit ed55f95a3adb532efcd2cceb480585d2591d0115: typecheck, production build, Chromium installation and Playwright all passed.
- Integrated run 42232693435 on that source commit: API/PostgreSQL validation passed; reusable Product Factory worker build passed; integrated Compose demo smoke failed at the initial storefront HTML assertion.
- The failed Compose run logged an initial EF Core lookup of __EFMigrationsHistory that returned relation-not-found, then reported both migrations applied and the demo seeder completed. This is not established as the root cause of the storefront assertion.
- Follow-up source commit 4c75ff444f630a72df6be5dec94b409024ff4f27 added five checkpoints: API readiness, catalogue API response, storefront server-rendered product, console and all nine workspaces, and API liveness. Failure diagnostics print API/seed logs and the PostgreSQL migration-history schema/search_path.
- Latest diagnostic workflow runs at audit time: frontend 42235074435 and API/PostgreSQL 42235074481. Both were in progress. The worker job in the integrated run had passed; API migration/test and Compose stack jobs were still running.

## Conflict/integration decision

No merge conflict was resolved in a local working tree during this audit. The execution environment provides GitHub API operations but no local shell/checkout, so git status, local branches, uncommitted changes, git log graph, merge-base conflict files, and local test commands cannot be inspected. Do not claim these checks occurred.

Safe next sequence:
1. Obtain a safe local clone/worktree and inspect git status, all refs, full graph, PR merge bases, and unique commits.
2. Integrate PR #4 catalogue/API/schema/contracts/tests first, preserving current develop behavior.
3. Integrate PR #5 archive inspection/manifest validation/tests next, ensuring PR #8 worker functionality remains present.
4. Integrate PR #9 after checking its branch against the now-integrated develop.
5. Run all frontend, API, worker, Compose, and workspace acceptance tests on the exact resulting develop SHA.
6. Only then reconcile develop/main and merge PR #6 after reviewing the 20 main-only and 153 develop-only commits.
7. Delete a feature branch only after proving its unique commits are represented in develop/main and no open PR or release process depends on it.

## Safety

No force push, hard reset, clean, branch deletion, production deployment, paid cloud provisioning, or live payment action was performed. No local checkout state was modified.
