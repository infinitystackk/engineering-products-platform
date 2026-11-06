# Frontend Demo Progress

Last updated: 2026-11-06; source audited at develop HEAD `d95210a7ddd9c7818084f75416a4be447231dec8`.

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
- [ ] Playwright: failed in run 42229449085; 4 passed, 2 failed (command palette accessible-name mismatch; missing `/console/products` route).
- [ ] Integrated Compose: failed in run 42229449151; API/PostgreSQL test job and reusable worker job passed, demo smoke failed.
- [ ] Local browser walkthrough and localhost stack not run during audit.
- [ ] Responsive, console-error and full product-action acceptance not fully verified.

## Next

Follow `NEXT_STEPS.md`. Do not mark the integrated demo complete until all browser E2E and integrated Compose smoke checks pass on the latest develop commit, and local browser walkthrough is recorded.

## Stabilization changes in PR #9 (verification pending)

- Added the static `/console/products` route and retained the shared `EngineeringConsole` implementation.
- Corrected pathname parsing so `/console/products` renders the catalogue while `/console/products/{slug}` resolves a workspace.
- Expanded command-palette search to all nine product definitions; previously the seven-result cap excluded Infrastructure as Code.
- Added accessible names/dialog semantics and Enter-key navigation for command palette search; aligned the catalogue search accessible name with its Playwright locator.
- Extended integrated Compose smoke coverage to request the catalogue and all nine workspace routes.
- Changes are on `fix/demo-stabilization` in [PR #9](https://github.com/Ravi-kumar532/engineering-products-platform/pull/9). No local checkout, npm/Playwright execution, Docker Compose run, or responsive browser walkthrough is available in this execution environment. CI results are not yet available; no pass is claimed.

### Compose failure investigation

Inspected the demo Compose definitions, API `Program.cs`, `PlatformDbContext`, design-time factory, database health check, and Product Factory seeder. The migration, API, and seeder services all receive a `ConnectionStrings__Postgres` value built from the same Compose `POSTGRES_DB`, `POSTGRES_USER`, and `POSTGRES_PASSWORD` variables; the API does not call `Database.Migrate()` at startup, and the seeder uses that same connection string directly. The previous CI job log confirms both migrations were applied and the seeder completed, then PostgreSQL logged an unqualified query against `"__EFMigrationsHistory"` that failed. The base Compose healthcheck previously called `pg_isready` without `-h`, which can probe the temporary Unix-socket-only server used by the official PostgreSQL image during initialization rather than requiring the final TCP listener. Updated the healthcheck to probe `127.0.0.1` over TCP, so `service_healthy` means the actual network endpoint used by migration/API clients is ready. Added a CI diagnostic query to report the history table schema and search_path. This is a concrete startup-readiness correction, but the relationship to the missing-history-table symptom is still a hypothesis until the updated Compose workflow passes; no migration files or search-path configuration were changed.
