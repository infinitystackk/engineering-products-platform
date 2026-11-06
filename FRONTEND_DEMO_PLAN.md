# Frontend Demo Plan

## Goal
Deliver a premium AI-native engineering console using the existing Next.js 15.5.28 / React 19 / TypeScript app. Preserve the catalogue storefront and backend integration. Use no new frontend dependencies unless an existing-stack limitation proves a dependency necessary.

## Routes
- `/`: existing catalogue-backed storefront.
- `/products`: existing searchable engineering portfolio.
- `/console`: integrated control-plane overview.
- `/console/products/mlops`
- `/console/products/aiops`
- `/console/products/dbops`
- `/console/products/llmops`
- `/console/products/devops`
- `/console/products/argocd`
- `/console/products/helm`
- `/console/products/monitoring`
- `/console/products/iac`

## Shared architecture
- `apps/web/lib/demo-data.ts`: typed product definitions, environments, projects, deterministic sample activity and chart series.
- `apps/web/components/engineering-console.tsx`: shared responsive shell and route-aware product workspace.
- `apps/web/app/console/**`: thin App Router route entrypoints.
- `apps/web/app/globals.css`: existing storefront styles plus console tokens, components, responsive breakpoints and reduced-motion rules.
- Demo state is versioned in browser localStorage; external API adapters are not faked.

## Product workspace design
Every product has product-specific metrics, data table, capability list, trend visualization and quick-action controls. Additional contextual controls cover IaC provider selection, LLM prompt drafting and Monitoring log filtering. Shared state tracks activity, run counters, incidents, alerts and deployment counts.

## Design direction
Dark-first charcoal/navy surfaces, green signal accent, high-contrast typography, compact operational tables, lightweight SVG sparkline graphics, subtle hover/toast transitions and mobile navigation. Light theme is available. Reduced-motion preferences disable nonessential transitions.

## Demo data policy
Use deterministic, fictional sample data. Display Demo mode and sample-data disclaimers. Actions update local demo state and activity only. No credentials, cloud SDKs, external LLM calls or paid service dependencies are required.

## Validation sequence
1. TypeScript typecheck.
2. Next.js production build.
3. Compose integration smoke test for storefront, console overview and IaC workspace.
4. Browser walkthrough of all nine modules.
5. Keyboard/command palette, theme, project/environment, filters, forms and notifications.
6. Local persistence after reload.
7. Mobile/tablet/desktop layout checks and reduced-motion behavior.
8. Add Playwright E2E suite when the browser runner is available; record only executed results.
