# Next Task

## Current milestone
Stabilize the integrated demo branch before expanding product scope.

## Tasks
1. Fix the failing demo image build by tracking apps/web/public/.gitkeep or making the Dockerfile handle an absent public directory safely.
2. Trigger and verify the complete GitHub Actions workflow on develop; the API/PostgreSQL job passed in run 42219690712.
3. Investigate the 3 npm advisories (2 high, 1 critical) with dependency paths and safe compatible upgrades. Avoid forced major upgrades; commit and verify a lockfile.
4. Fix the Autoprefixer CSS warning.
5. Reconcile open PRs #4, #5 and #8 and their feature-branch dependency chain. Merge only after checks pass and preserve unmerged commits.
6. Keep PR #6 (develop -> main) open until integrated develop checks and required review are green.
7. Continue Product Factory templates, allowlisted parameter schemas, isolated execution, provenance, SBOM and private quarantine.
8. Implement marketplace identity/tenant/RBAC, customer accounts, sandbox order/payment lifecycle, entitlements and secure downloads.
9. Deliver one complete end-to-end workflow for each engineering product module.
10. Add Azure DevOps templates, reusable GitHub Actions, OIDC, environment protections, cloud adapters, IaC and PowerShell automation.

## Acceptance criteria for this milestone
- Demo Compose stack builds and starts on a clean CI runner.
- Storefront, API, PostgreSQL and seeded Catalogue work together.
- API and demo smoke tests pass.
- npm advisories are triaged and remediated or explicitly documented with an approved exception.
- Status documentation reflects only verified results.
- No unapproved paid infrastructure, production changes or live payments.
