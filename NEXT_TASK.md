# Next Task

## Active milestone: frontend-first integrated demo
The governing task is `FRONTEND_DEMO_PLAN.md`. Complete and verify the frontend demo before expanding backend/cloud production scope.

## Immediate verification
1. Inspect the latest `Frontend demo validation` workflow. Fix TypeScript/build errors from logs.
2. Inspect the latest `API and PostgreSQL validation` run. Confirm Compose smoke checks for storefront, `/console`, and `/console/products/iac`.
3. Run the integrated stack locally when a local execution environment is available: `make demo-up`; browse `http://localhost:3000/console`; stop with `make demo-down`.
4. Walk all nine product routes and execute each product's quick actions. Verify localStorage persistence, project/environment selection, notifications, theme and command palette.
5. Add Playwright browser tests for navigation, product actions, state persistence and responsive layouts. Do not report E2E success until tests execute.
6. Update `DEMO_PROGRESS.md` with actual workflow/browser evidence and fix all failures.

## Product demo acceptance
- Overview and nine dedicated workspaces render.
- Each module has meaningful sample inventory, metrics, capabilities and demo actions.
- Search/filter, navigation, project/environment, notifications, command palette and theme controls work.
- Actions visibly update local demo state and activity after refresh.
- Responsive layouts and reduced-motion preferences are respected.
- No dead buttons, broken routes or critical browser console errors.
- Production Next.js build and automated tests pass.

## After frontend demo is verified
Continue dependency order from `IMPLEMENTATION_STATUS.md`: OIDC/RBAC and audit, marketplace customer accounts/orders/sandbox payments/secure downloads, Product Factory publishing controls, then deeper product workflows and real integrations.

## Safety boundaries
Do not provision cloud resources or run real Helm/ArgoCD/database/model provider operations in this milestone. Keep all simulated actions labelled. Do not promote `develop` to `main` or delete feature branches while PRs remain open.
