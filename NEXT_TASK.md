# Next Task

Active milestone: frontend-first integrated demo. Audited source ref: `develop` at `d95210a7ddd9c7818084f75416a4be447231dec8`; documentation-only commits may follow.

## Immediate work

1. Add `apps/web/app/console/products/page.tsx` as a static route rendering the existing shared product catalogue mode. Do not duplicate catalogue UI.
2. Ensure `/console/products` is distinct from `/console/products/{slug}` in route detection.
3. Inspect the actual command palette DOM/accessibility labels. Fix IaC navigation label or test locator based on rendered UI.
4. Diagnose the integrated Compose failure. CI logs report migrations and seed completed, but a subsequent operation reports missing `__EFMigrationsHistory`. Verify database name, connection string, schema/search_path, startup order and migration lifecycle. Do not change migrations without proving cause.
5. Run frontend lint/typecheck, production build and Playwright; run full Compose smoke; update `DEMO_PROGRESS.md` with exact results.

Read `PROJECT_HANDOVER.md`, `PROJECT_STATUS.md`, `NEXT_STEPS.md`, `DEMO_GUIDE.md`, `TECHNICAL_DECISIONS.md`, `AGENTS.md` and `DECISIONS.md` first.

## Acceptance criteria

- `/console/products` displays searchable/filterable nine-product catalogue.
- All nine `/console/products/{slug}` workspaces render.
- Command palette works by Ctrl/Cmd+K and navigates to IaC with accessible labels.
- All Playwright tests pass without disabling tests.
- Compose smoke passes storefront, seeded catalogue, console overview, product index, IaC route and API health.
- Local responsive walkthrough and browser console inspection recorded.
- Demo operations remain visibly simulated.

## Safety

Inspect `git status --short` and preserve local modifications. No reset/clean/force push. Keep `main` and `develop`; preserve branches with open PRs. No live cloud apply, production deployment, external provider operation or live payment activation.
