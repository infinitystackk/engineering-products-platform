# Next Steps — Exact Continuation Plan

Audit baseline: remote develop `423d2bd57577d485c8ab31b2d57eb04ce0545fa0`; stabilization work is isolated on `fix/demo-stabilization`. Last checked 2026-11-06 UTC. See `PROJECT_HANDOVER.md` and `BRANCH_INTEGRATION_REPORT.md`.

## Active milestone

**Frontend-first integrated demo — incomplete.** Frontend CI passed typecheck, production build and Playwright on commit `ed55f95a3adb532efcd2cceb480585d2591d0115`. API/PostgreSQL and worker validation passed in run `42235332198`; Compose smoke failed because the storefront rendered its API-error state despite successful API readiness and catalogue response. A follow-up commit adds a direct in-container Node fetch diagnostic; runs `42236705796` and `42236706292` were pending at last check.

## Next task: isolate the web-container-to-API fetch failure

1. Check the latest PR #9 frontend and integrated workflow results on branch head `8b8f38e11bd62e52989fe8b34a715d429305a98b`.
2. Read the new checkpoint output. It verifies the unfiltered and category-filtered API responses, then runs Node `fetch` from inside the web container using its runtime `PLATFORM_API_URL`. This distinguishes Docker DNS/network/environment problems from Next.js server-side rendering behavior.
3. If the in-container fetch fails, fix the Compose service network/configuration. If it passes, inspect the captured `[storefront] Catalogue API request failed` error and Next standalone runtime configuration.
4. Keep the API error visible in logs; do not hide the failure or weaken the homepage smoke assertion.
5. Once storefront smoke passes, run all nine workspace route assertions and the full Playwright suite on the exact same head.
6. Complete a browser walkthrough at desktop and mobile sizes, including browser console review. This requires a real browser-capable local/remote environment and has not been done here.
7. Only then assess remaining demo journeys and update the feature matrix. Do not imply customer accounts, checkout, orders or downloads exist when they do not.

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
