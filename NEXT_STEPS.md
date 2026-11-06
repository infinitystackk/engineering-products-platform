# Next Steps — Exact Continuation Plan

Audit baseline: develop `d95210a7ddd9c7818084f75416a4be447231dec8` (2026-11-06 UTC). See `PROJECT_HANDOVER.md` for verified repo and architecture detail.

## Active milestone

**Frontend-first integrated localhost demo — incomplete.** The frontend TypeScript check and production build pass in CI, but E2E and integrated Compose smoke checks fail. Do not claim demo acceptance.

## Next task: repair product catalogue route and Playwright failures

### Objective

Make the nine product catalogue accessible at `/console/products`, fix the failing command palette E2E interaction using the actual accessible UI, then rerun all frontend and integrated Compose CI checks. Preserve all existing storefront, API, product workspaces and branch/PR history.

### Files to inspect first

- `apps/web/app/console/page.tsx`
- `apps/web/app/console/products/[slug]/page.tsx`
- **Create:** `apps/web/app/console/products/page.tsx` (static route takes precedence over `[slug]`)
- `apps/web/components/engineering-console.tsx` (catalogue render, command palette JSX, navigation and accessibility labels)
- `apps/web/e2e/console.spec.ts`
- `apps/web/playwright.config.ts`
- `.github/workflows/web-validation.yml`
- `.github/workflows/compose-validation.yml`
- `docker-compose.demo.yml`, `services/api/EngineeringProducts.Api/Migrations/*`, API/worker DbContext configuration
- `DEMO_PROGRESS.md`, `PROJECT_STATUS.md`

### Implementation details

1. Add a static App Router page at `apps/web/app/console/products/page.tsx` that renders the shared console in product-index mode. Keep the dynamic slug page for individual product details. Do not add a duplicate catalogue implementation; reuse the existing `renderProducts` branch in `EngineeringConsole`.
2. Verify route detection in `EngineeringConsole`: pathname `/console/products` must select Products/catalogue view; `/console/products/{slug}` must select a product workspace. Avoid relying on only the last path segment when that segment is the literal `products`.
3. Inspect the actual command palette DOM and accessible names. Update the E2E locator to the real accessible item, or improve the UI label if the intended navigation item is inaccessible. Keep keyboard navigation and focus behavior usable.
4. Review the command-palette test's expected navigation destination. Confirm it opens IaC, then verify AWS selection, theme toggle and demo disclaimer.
5. Diagnose Compose failure from the full run logs. The API/PostgreSQL validation job and worker build passed, but integrated demo smoke failed. Logs show migrations reported applied and seed reported success, yet an EF query later reported missing `__EFMigrationsHistory`. Check whether migration and API/seed use the same DB, connection string, schema/search_path, database lifecycle and volume; reproduce from a clean disposable Compose project. Do not delete user data or change migrations without a proven cause.
6. Check all other E2E tests for flakiness and ensure tests isolate localStorage (new browser context per test or explicit reset).
7. Keep demo action language explicitly simulated. Do not connect cloud credentials or live providers.

### Dependencies

- Node.js 22 and npm for frontend.
- Chromium installed by CI using `npx playwright install --with-deps chromium`.
- Docker Engine + Compose v2 for integrated demo.
- .NET 10 SDK is used inside Compose SDK image and for local API tests.
- PostgreSQL 16 via Compose.
- A local-only `.env` with a non-default password.

### Testing sequence

From `apps/web`:
```sh
npm install
npm run lint
npm run build
npx playwright install chromium
npm run test:e2e
```

From repository root:
```sh
make setup
# Edit .env; use a unique local-only password.
docker compose config --quiet
make demo-up
make demo-ps
curl --fail http://localhost:8080/health/live
curl --fail http://localhost:8080/health/ready
curl --fail http://localhost:3000/
curl --fail http://localhost:3000/console
curl --fail http://localhost:3000/console/products
curl --fail http://localhost:3000/console/products/iac
make demo-logs
make demo-down
```

After focused local tests, push to `develop` and inspect the newly triggered GitHub Actions runs. Do not mark a gate complete until the latest develop SHA has green frontend E2E, API/PostgreSQL, integrated Compose smoke and reusable worker jobs.

### Acceptance criteria

- `/console` shows overview.
- `/console/products` shows searchable/filterable nine-product catalogue (not Unknown module).
- Each of nine `/console/products/{slug}` routes loads the correct workspace.
- Command palette opens with Ctrl/Cmd+K, exposes accessible navigation labels and routes correctly.
- Theme, IaC provider, filters, quick actions and local persistence pass E2E.
- All Playwright tests pass on CI; no test is skipped to obtain green status.
- Integrated Compose smoke passes for storefront, seeded catalogue, console overview, product index, IaC workspace and API health.
- No critical browser console errors and no broken responsive layouts; inspect mobile viewport.
- Update progress docs with exact run IDs/SHA/results. No live provider integration is implied.

## Subsequent work only after demo gate is green

1. Fix and merge existing PR dependencies in order (#4 catalogue, #5 factory ingestion, #8 worker dependency/branch, then #6 develop → main) after reviewing checks and PR graph. Do not retarget or merge blindly; #8 currently targets the feature/product-factory-ingestion branch.
2. Implement OIDC token validation, scoped RBAC, tenant isolation, audit events and negative authorization tests.
3. Marketplace customer accounts, orders, sandbox payment provider/webhooks, entitlements and secure downloads.
4. Product Factory publishing workflow: isolated builds, quarantine, approvals, SBOM/provenance and artifact storage.
5. Real product-specific APIs/adapters, then approved multi-cloud deployment integrations.

## Branch and safety rules

- Preserve `main` and `develop`; do not delete open-PR branches.
- No force push, reset, clean or branch deletion without first inspecting and preserving local work.
- GitHub audit showed branches not protected; configure branch protection/rulesets with owner/admin access, do not assume protection exists.
- No production deployment, paid cloud apply or live payment activation without explicit approval.
