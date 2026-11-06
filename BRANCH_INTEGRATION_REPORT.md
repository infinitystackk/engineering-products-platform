# Branch Integration Report

Audit date: 2026-11-06
Repository: https://github.com/Ravi-kumar532/engineering-products-platform
The original audit below records the pre-reconciliation state. A local checkout and GitHub refs were reviewed again on 2026-11-06; see the final update at the end.

## Historical executive status (superseded by final update)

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

## Pull request state at initial audit

| PR | Scope | Remote state | Action |
|---|---|---|---|
| #4 | Catalogue Product Registry | Open; targets develop | Preserve; requires history-aware integration |
| #5 | Product Factory ingestion and archive inspection | Open; targets develop | Preserve; requires history-aware integration |
| #6 | develop to main | Open | Do not merge until histories and develop CI are reconciled |
| #8 | Deterministic Product Factory worker | Closed | Worker changes are on feature/product-factory-ingestion; equivalent foundations are on develop via `8e23c0b` |
| #9 | Frontend/demo stabilization | Merged to develop as `09c66d4` | Source head `22bb405` passed frontend and integrated CI |

PR #8's closed status alone does not prove the worker is in develop; the develop tree was inspected and contains the worker foundations via `8e23c0b`. PR #9 has since merged to develop as `09c66d4`.

## Ancestry and divergence at initial audit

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

## CI evidence at initial audit

- Frontend run 42232693229 on PR #9 source commit ed55f95a3adb532efcd2cceb480585d2591d0115: typecheck, production build, Chromium installation and Playwright all passed.
- Integrated run 42232693435 on that source commit: API/PostgreSQL validation passed; reusable Product Factory worker build passed; integrated Compose demo smoke failed at the initial storefront HTML assertion.
- The failed Compose run logged an initial EF Core lookup of __EFMigrationsHistory that returned relation-not-found, then reported both migrations applied and the demo seeder completed. This is not established as the root cause of the storefront assertion.
- Follow-up source commit 4c75ff444f630a72df6be5dec94b409024ff4f27 added five checkpoints: API readiness, catalogue API response, storefront server-rendered product, console and all nine workspaces, and API liveness. Failure diagnostics print API/seed logs and the PostgreSQL migration-history schema/search_path.
- Latest diagnostic workflow runs at audit time: frontend 42235074435 and API/PostgreSQL 42235074481. Both were in progress. The worker job in the integrated run had passed; API migration/test and Compose stack jobs were still running.

## Conflict/integration decision at initial audit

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

## Final reconciliation and release preparation — 2026-11-06

- PR #4 and #5 were closed as superseded after comparing their trees to `develop`; their source branches were kept. Catalogue, Product Registry, package inspection and Product Factory foundations are already represented on `develop` through `8e23c0b` and later commits. Using either stale branch snapshot would remove newer code and tests.
- `main` was merged into `develop` with merge commit `9ad2fb93d9d290df74ade0d0a9b04cf6990f6001`. The resulting tree is unchanged from the prior `develop` tree; the merge aligns ancestry without rolling back newer code. The Compose workflow retained `develop`'s migration/API/worker/demo checks and `main`'s concurrency setting.
- PR #6 is open, mergeable, and in draft as `release: promote validated develop to main`. It now points from `develop` at `9ad2fb9` to `main` and documents the release scope and gates. It was not merged.
- On that exact head, API/PostgreSQL migration and tests, container smoke, worker build, integrated Compose seeded-catalogue/all-routes smoke, Terraform validation, and PowerShell tests passed (runs `42248374691`, `42248374697`, `42248374657`). Frontend typecheck/build passed in `42248374616`; Playwright was still pending at the last check while Chromium installation remained in progress.
- No production deployment, Terraform apply, or production database migration was run. Keep PR #6 draft until Playwright completes and a reviewer checks the 121-file release diff.


## Demo review update — 2026-11-06

- Latest reviewed PR #9 head after documentation updates: `85d8bb693d7b4e7411e6b76354453fa2560a91c9`; PR #9 remains open and mergeable according to GitHub metadata, but mergeability is not acceptance.
- Frontend run `42232693229` passed on earlier code head `ed55f95a3adb532efcd2cceb480585d2591d0115`.
- Integrated run `42235332198`: API/PostgreSQL tests/migrations passed; worker build/tests passed; Compose smoke failed. API readiness and seeded catalogue API both passed, but storefront SSR showed its catalogue API error state.
- Migration diagnostics found `__EFMigrationsHistory` in schema `public` after migrations. A native GSSAPI library warning appears in API logs while the catalogue query succeeds. Neither is confirmed as the storefront root cause.
- Diagnostic follow-up `8b8f38e11bd62e52989fe8b34a715d429305a98b` adds unfiltered/filtered API tests, an in-web-container Node fetch against runtime `PLATFORM_API_URL`, and storefront fetch-error logging. Runs `42236705796` and `42236706292` were pending at the time queried.
- Documentation commits advanced PR head to `85d8bb693d7b4e7411e6b76354453fa2560a91c9`; runs `42236921161` and `42236921142` were pending at the time queried.
- Source review confirms a polished custom CSS storefront and shared console with responsive breakpoints, reduced-motion rules, SVG sparkline graphics, nine workspace sample screens, keyboard command palette and localStorage demo state. This is a source-level design assessment only; no rendered browser inspection or screenshot is available.
- Storefront product detail, customer account, cart, checkout, order history and customer download journeys remain unimplemented. No demo credentials are configured.
- Local clone attempt from the execution container failed because it could not resolve github.com; GitHub connector operations were used. No local test or Compose execution is claimed.

## Integration completed — 2026-11-06

- Initial local checkout was empty on `master`; fetched all refs and verified a clean tree before checkout. The stabilization fix was committed as `22bb405387e16d1d6fc1694334dd0fc82e80a34b` and pushed without force. PR #9 merged with a merge commit to `develop`: `09c66d414d0430f142f53d7e19083f7c1b788d87`.
- Root cause is confirmed from the configured host-filtering middleware and exact response body: `AllowedHosts` omitted internal Compose host `api`. Added that hostname without widening to wildcard.
- PR-head frontend run [42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484) passed typecheck, production build, Chromium install and Playwright. Integrated run [42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418) passed API tests/migrations, Docker image build, Compose smoke and worker build/tests. Duplicate run [42244051266](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244051266) also passed. Smoke log confirms `PLATFORM_API_URL=http://api:8080`, catalogue HTTP 200 with the seeded product, successful storefront SSR and all nine route checks.
- Local `npm run lint`/`npm run build` passed; `npm audit` reports zero vulnerabilities after the PostCSS 8.5.23 override and lockfile. Local Playwright could not launch because Chromium was unavailable. Local backend restore/test could not run because the installed SDK is .NET 8 while projects target .NET 10. Docker is not installed, so there was no local Compose run.
- Actual Next.js production frontend was opened in the browser: console overview, catalogue index, IaC workspace, command palette → IaC, simulated plan action and all nine workspace URLs were inspected. Local storefront showed its API-disconnected state because API/Compose was not running. Browser captures were taken during this session; no screenshot files were exported.
- Develop already contains catalogue and Product Factory foundations via `8e23c0b`. PR #4/#5 are closed as superseded; both source branches remain intact. PR #8 is merged into the ingestion feature branch. No branch was deleted.
- `main` is now an ancestor of `develop` through `9ad2fb9`. PR #6 remains open, mergeable, and draft at that head. The current release-head workflow state is recorded in the final reconciliation section above; Playwright and reviewer approval remain outstanding.
- Security review: only `.env.example` is tracked; no local `.env` or production secret was created. npm audit reports zero advisories after locking PostCSS 8.5.23. Authentication/tenant authorization, real payment, secure downloads, and live cloud operations are not implemented; demo controls remain local/mock.
