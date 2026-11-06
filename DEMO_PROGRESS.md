# Frontend Demo Progress

Last updated: 2026-11-06; PR #9 merge commit on `develop`: `09c66d414d0430f142f53d7e19083f7c1b788d87`.

## Implemented
- [x] Existing storefront and portfolio preserved.
- [x] Shared overview console and nine product workspaces.
- [x] Product sample metrics, tables, capabilities and simulated actions.
- [x] Browser-local demo activity/counter persistence.
- [x] Deployments, Workflows, Activity, Integrations and Settings views.
- [x] Command palette, notifications, project/environment selectors and theme toggle.
- [x] Responsive CSS, SVG trend graphics, subtle motion and reduced-motion support.
- [x] Playwright config and six E2E tests.
- [x] Frontend TypeScript check and production build in CI.

## Verification
- [x] Typecheck passed: [run 42229449085](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42229449085).
- [x] Production build passed: [run 42229449085](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42229449085).
- [x] Playwright passed on PR #9 commit `ed55f95a3adb532efcd2cceb480585d2591d0115`: [frontend run 42232693229](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42232693229).
- [x] Frontend Playwright passed on PR #9 source head `22bb405387e16d1d6fc1694334dd0fc82e80a34b`: [run 42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484).
- [x] Integrated API/PostgreSQL, migration, Compose SSR and all-nine-route smoke passed: [run 42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418).
- [x] Local browser inspection covered console, catalogue index, IaC action and all nine workspace routes. Full local API/Compose/browser-console review remains unavailable on this Docker-less host.

## Next

Follow `NEXT_STEPS.md` for remaining local host validation and product scope; source-head CI demo gates passed and PR #9 is merged.

## Stabilization changes in PR #9 (verified and merged)

- Added the static `/console/products` route and retained the shared `EngineeringConsole` implementation.
- Corrected pathname parsing so `/console/products` renders the catalogue while `/console/products/{slug}` resolves a workspace.
- Expanded command-palette search to all nine product definitions; previously the seven-result cap excluded Infrastructure as Code.
- Added accessible names/dialog semantics and Enter-key navigation for command palette search; aligned the catalogue search accessible name with its Playwright locator.
- Extended integrated Compose smoke coverage to request the catalogue and all nine workspace routes.
- Changes were merged from `fix/demo-stabilization` in [PR #9](https://github.com/Ravi-kumar532/engineering-products-platform/pull/9). Current CI and browser evidence is in the verification update at the end of this document.

### Historical Compose failure investigation

Inspected the demo Compose definitions, API `Program.cs`, `PlatformDbContext`, design-time factory, database health check, and Product Factory seeder. The migration, API, and seeder services all receive a `ConnectionStrings__Postgres` value built from the same Compose `POSTGRES_DB`, `POSTGRES_USER`, and `POSTGRES_PASSWORD` variables; the API does not call `Database.Migrate()` at startup, and the seeder uses that same connection string directly. The previous CI job log confirms both migrations were applied and the seeder completed, then PostgreSQL logged an unqualified query against `"__EFMigrationsHistory"` that failed. The base Compose healthcheck previously called `pg_isready` without `-h`, which can probe the temporary Unix-socket-only server used by the official PostgreSQL image during initialization rather than requiring the final TCP listener. Updated the healthcheck to probe `127.0.0.1` over TCP, so `service_healthy` means the actual network endpoint used by migration/API clients is ready. Added a CI diagnostic query to report the history table schema and search_path. This is a concrete startup-readiness correction, but the relationship to the missing-history-table symptom is still a hypothesis until the updated Compose workflow passes; no migration files or search-path configuration were changed.


## Earlier diagnostic follow-up (superseded by the verified fix below)

Commit `4c75ff444f630a72df6be5dec94b409024ff4f27` replaces the one-shot Compose smoke with explicit API readiness, catalogue API, storefront SSR, console and nine-workspace checkpoints. Failures emit API/seed logs and migration-history schema/search_path diagnostics. CI for this commit is not yet available. The previous EF history lookup failure was followed by successful migrations and seed completion; it is not proven to cause the storefront assertion. This environment has no local checkout/shell/npm/Playwright/Docker Compose execution capability, so no local results are claimed.


## Historical CI diagnosis before the host-filtering fix — 2026-11-06

- [Integrated run 42235332198](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42235332198): API/PostgreSQL job passed; reusable Product Factory worker build/test passed; Compose job failed.
- Compose checkpoint 1 (API readiness) passed. Checkpoint 2 (category-filtered catalogue API) passed and returned the seeded `sample-cloud-foundation` record.
- Checkpoint 3 (storefront SSR) failed. Captured HTML showed the homepage's explicit `Catalogue is not connected yet` state and `00 PRODUCTS`, even though the API request from the CI host returned the sample product.
- API logs showed a native `libgssapi_krb5.so.2` load warning but successfully executed the catalogue SQL. The migration-history diagnostic found the history table in schema `public`; migrations and demo seed reported completion. These are not confirmed as the homepage failure cause.
- Follow-up commit `8b8f38e11bd62e52989fe8b34a715d429305a98b` adds unfiltered + filtered API checks, performs a Node fetch from inside the web container using runtime `PLATFORM_API_URL`, and logs caught storefront fetch exceptions. Runs [42236705796](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42236705796) and [42236706292](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42236706292) were pending at last status query.
- No local browser or Compose stack was available; no screenshots or visual inspection are claimed.

## Verification update — 2026-11-06

PR #9 source head `22bb405387e16d1d6fc1694334dd0fc82e80a34b` is merged to `develop` as `09c66d414d0430f142f53d7e19083f7c1b788d87`. Root cause was API host filtering: `AllowedHosts` did not include `api`. On the source head, frontend/Playwright [42244059484](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059484), integrated API/PostgreSQL/Compose/worker [42244059418](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244059418), and duplicate [42244051266](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42244051266) passed. Integrated smoke verified web-container API HTTP 200, seeded product SSR, console/catalogue and nine workspace routes.

Local lint/typecheck and production build passed; `npm audit` reports zero vulnerabilities with PostCSS 8.5.23. The running local frontend was visually inspected in the browser and the nine workspace URLs, command palette to IaC and a simulated IaC plan action were checked. Docker is unavailable, so local API/Compose integration could not be run and the local storefront shows its explicit disconnected state. Local Playwright was blocked by missing Chromium; local backend restore/test was blocked by SDK 8 versus target .NET 10. No separate post-merge develop push-check result was returned by the connected workflow query.
