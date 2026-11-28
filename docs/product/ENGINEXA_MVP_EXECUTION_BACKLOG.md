# Enginexa Free-Only MVP — Delivery Backlog

**Owner decision:** 2026-11-10 — free-only MVP; checkout disabled.
**Source of truth:** [Enginexa requirements and launch plan](ENGINEXA_REQUIREMENTS_AND_LAUNCH_PLAN.md)
**Baseline audit:** [Phase 0 audit](ENGINEXA_PHASE_0_AUDIT.md)

## MVP contract

The first release is a free engineering-solutions marketplace. Sellers publish reviewed, immutable ZIP releases. Buyers can discover a published listing, acquire a free release, and download that exact release only while the entitlement is active.

**Disabled / excluded:** paid listings, checkout, payment forms, payment providers, payment webhooks, refunds, payouts, publication fees, purchase commissions, private Git integrations, execution of uploaded code, and any mock payment flow.

## Delivery sequence

### MVP-0 — Close baseline and protect the working path
- Keep work on `feature/enginexa-mvp-free-only`; do not push feature changes directly to `main`.
- Keep requirements and audit documents current.
- Restore actual GitHub Actions runner execution and record real build/test evidence.
- Confirm whether `develop` should be fast-forwarded to `main`; do not merge divergent history or force-push.

### MVP-1 — Buyer acquisition and entitlement API (P0)
- Add a durable entitlement bound to buyer subject and exact published release ID.
- Add authenticated, idempotent free-acquisition endpoint.
- Reject unpublished, unapproved, suspended/hidden, paid, or otherwise unavailable listings.
- Enforce database uniqueness so concurrent duplicate requests cannot create duplicate entitlements.
- Record acquisition and denial audit events without exposing buyer secrets.
- Add tests for anonymous access, paid listing rejection, unpublished listing rejection, duplicate acquisition, and cross-user isolation.

### MVP-2 — Entitlement-controlled delivery (P0)
- Add authenticated download endpoint bound to entitlement and exact release.
- Re-check entitlement state and listing/release publication state on every download.
- Stream private artifact bytes; never return a permanent storage path or public object URL.
- Audit successful and denied delivery.
- Test no-entitlement, revoked-entitlement, wrong-buyer, hidden listing, wrong release, and successful download cases.

### MVP-3 — Buyer experience (P0)
- Complete listing detail with release, compatibility, dependencies, licence, evidence, instructions, support and deliverables/exclusions.
- Add explicit “Get for free” acquisition state (not a checkout/cart/payment affordance).
- Add buyer library listing acquired releases and download history.
- Show useful states for already acquired, unavailable, and download failure.
- Keep paid functionality absent from active MVP UI.

### MVP-4 — Seller listing quality and moderation (P0)
- Ensure required listing metadata is captured and validated.
- Preserve seller ownership checks and moderation before public visibility.
- Add moderation evidence and a clear changes-requested/rejected lifecycle.
- Ensure listing suspension/visibility removal blocks future acquisition and download where policy requires it.

### MVP-5 — Security, operations and launch evidence (P0)
- Select/configure production identity and require MFA for privileged admins.
- Establish quarantine retention and scanning/risk controls; do not execute uploaded packages.
- Add production-grade private object storage before public launch.
- Complete security review, privacy/terms/licence/support/takedown policies.
- Prove CI, migrations, browser flows, backups/restore, monitoring and incident response.
- Keep ₹0 Mac staging lean; no domain or paid cloud resource without explicit approval.

## Exit gates

The free-only MVP is not launchable until a seller can publish a moderated ZIP release; a buyer can find and acquire it for free; an entitlement is durable, unique and release-specific; downloads are private and entitlement-checked on every request; revoked/hidden releases cannot be acquired or downloaded; and security, identity, legal, CI, backup/restore and operations gates are verified.

## Implementation reporting

For each increment record: requirement, files changed, migration, tests added, actual build/test result, CI run, remaining risk, and commit SHA. Distinguish source review from executed validation. Do not claim runtime or security verification without evidence.

## Current implementation snapshot — 2026-11-10

The first backend increment has been committed to `feature/enginexa-mvp-free-only`:

- Seller listing validation accepts only `free` pricing and rejects a positive amount.
- Public catalogue and public vendor catalogue exclude any non-free or positive-price listing.
- Marketplace entitlement persistence is release-specific, unique per buyer subject and release, and has active/revoked states.
- Authenticated free-acquisition endpoint is idempotent and records a successful acquisition audit event.
- Authenticated buyer library endpoint returns only the current subject's entitlements.
- Private release download endpoint checks the active entitlement, exact release publication state, current listing approval/visibility and free-only status on every request; it streams the private artifact and sets `Cache-Control: private, no-store`.
- Storefront seller form offers only Free and explains that checkout is disabled; product detail has a Get for free action; buyer library lists acquired releases and provides authenticated ZIP download links.
- API integration tests cover authentication, idempotent acquisition, buyer isolation, paid-listing exclusion and entitlement-gated download.

**Verification is still pending.** The latest Actions run on this branch is [42694658852](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42694658852); all four jobs failed before runner assignment (`runner_id: 0`, no steps). This is not source-test evidence. No local build, test, migration or runtime verification was available in this environment. Do not merge or call the API slice validated until a real runner executes the migration and test suite.

## MVP-3 / MVP-4 implementation increment — 2026-11-11

Committed on `feature/enginexa-mvp-free-only` after re-reading the mandatory requirements baseline:

- Public product detail lookup now enforces the same free-only and zero-price predicate as catalogue search and acquisition; paid products cannot be opened by guessing a slug.
- Product detail response and storefront now expose description, prerequisites, compatibility, platforms, dependencies, evidence links, required permissions, deliverables/exclusions, test scope, required external costs, rollback steps, license, support policy, release notes and publisher.
- Seller listing contract, persistence model and UI now capture the above disclosures. Required metadata and HTTPS evidence links are validated before a seller can submit for moderation.
- Added PostgreSQL migration `20261111220000_AddMarketplaceListingQualityMetadata` and updated EF model snapshot.
- Moderator API and admin review queue now include the disclosure fields; paid listings cannot be approved in the free-only MVP.
- Removed paid pricing options and amount/currency controls from the seller form. The API payload is forced to `pricingModel=free`.
- Buyer library uses an authenticated download action with explicit revoked/unavailable and network-failure feedback.
- Added API coverage for the public listing metadata response; the existing paid listing test also asserts that direct product-detail lookup returns 404.

**Not yet verified:** no local .NET build, EF migration execution, API tests, Next.js typecheck/build or browser tests have run. CI runner availability must be checked on this increment before merge. The download history view, full upload malware/secret/licence scanning, production identity/MFA, private object storage, legal/support policies and backup/restore/monitoring remain launch gates.

### Additional MVP-3 / MVP-4 work — 2026-11-11

- Buyer library now displays a buyer-scoped download history (last 100 attempts), including successful and denied outcomes.
- Added marketplace.download_audits with buyer subject, exact release, outcome and timestamp; successful and denied authenticated download attempts are persisted.
- Seller disclosures now include explicit attestations for distribution/licensing rights and absence of secrets, customer data, private keys and unauthorised proprietary assets. Both are required by API validation and rechecked before moderator approval.
- Public listing detail explicitly labels evidence as publisher-supplied, not Enginexa security certification.
- Vendor profile wording now says “Approved publisher”, avoiding an unsupported independent-verification claim.
- Added API assertions for seller declarations and buyer-isolated download history.

**Latest verification:** GitHub Actions still fails before runner allocation (runner_id: 0, zero steps); see latest run after this commit before treating the branch as validated. No build, migration execution or tests have run locally.
- Product detail and moderation queue now expose exact release ID, SHA-256 checksum, package size, package validation state/evidence and an explicit security-scan status of not-run (no malware/secret scanner is integrated). Admin E2E fixtures were updated for the expanded review contract.
- Paid Infrastructure full-bundle pricing affordance is also hidden; the page clearly states that only free demo exports are available during this MVP.
- Seller metadata now requires an explicit risk/impact classification (read-only, configuration-changing, infrastructure-changing or destructive). API validation rejects unsupported production-ready, secure and zero-downtime claims; buyers and moderators see the declared risk level.

### Infrastructure complete-provider export — 2026-11-11

- Full provider source packaging now preserves the original provider root under `terraform-iac/providers/<provider>/`, including root `main.tf`, typed `variables.tf`, `provider.tf`, `backend.tf`, `versions.tf`, dev/qa/staging/prod tfvars examples and every module directory.
- Export rejects symlink files/directories, VCS/Terraform working directories, unsupported file types, files over 1 MiB and source trees over 20 MiB.
- Fixed generated documentation newlines and expanded `VALIDATION_REPORT.md` with pinned revision, provider and module inventory. Generator status remains `NOT RUN` until CI evidence exists.
- Added a dedicated workflow to generate all three provider archives from pinned submodule revision `9edf5fb13b0fcd230f8dad406320202f513da6c6`, extract those exact archives, and run Terraform format/init/validate against provider roots and all modules. It writes a validation report into short-lived CI artifacts.
- No plan/apply/destroy, credentials, cloud API access or provisioning. Customer-facing complete provider export remains disabled; only the authenticated three-module free demo is exposed under the free-only MVP decision.

**Verification status:** workflow and tests are committed. Run `43065299174` failed before runner assignment (`runner_id: 0`, zero steps). The latest observed run `43065946317` remains pending with no job records; no source test or Terraform command has executed. Do not mark Infrastructure complete or validated until the exact-archive workflow passes and the generated reports are available.

### CI runner recovery investigation — 2026-11-15

- Re-read the mandatory requirements baseline from `main` before this follow-up.
- Re-ran failed jobs from the latest prior API/PostgreSQL, frontend, Terraform module and complete-provider export workflows. GitHub accepted the retries, but all jobs again failed before executing any step; the job-step API returned empty step arrays and no usable logs were available.
- Found that `.github/workflows/actions-runner-smoke.yml` was limited to pull requests targeting `develop`, while Enginexa PR #33 targets `main`. Updated the feature-branch workflow to include `main` pull requests and a push trigger on `feature/enginexa-mvp-free-only` so runner initialization can be tested independently.
- Diagnostic workflow commit: `603506f7da9a2826effdb20f5013e96ab7bc8f31` (PR trigger adjustment), followed by `f3fe06b13c54081fef06f3786dc1d58f1d920eec` (feature-branch push trigger).
- Smoke run [43732251665](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/43732251665) also failed before executing any steps. The corresponding PR-triggered smoke run [43732224866](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/43732224866) did the same.
- The new smoke workflow is now correctly triggered on pushes to this feature branch. The failure is therefore not explained by the previous branch-filter mismatch. The available GitHub Actions interface does not expose a runner assignment diagnostic or logs for these zero-step jobs; investigate repository/organization Actions runner availability and service-side job provisioning in GitHub settings/support.
- Latest feature head at this update: `f3fe06b13c54081fef06f3786dc1d58f1d920eec`.
- **Verification remains blocked.** No application build, test, migration, Terraform command, or browser test has executed. Keep PR #33 draft/unmerged and Infrastructure In Progress. After runner recovery, rerun all four validation workflows against the then-current head and inspect real step logs.


## MVP-5 increment — exact-release revocation governance (2026-11-15)

- Added a moderator/platform-admin endpoint `POST /api/admin/releases/{releaseId}/revoke`. It requires an authenticated moderator-level role and a non-empty reason; repeated revocation and non-published releases return conflict.
- Revocation changes only the selected immutable release state to `revoked`. Existing entitlements are retained as historical records, but the download endpoint already requires the exact release to remain `published`, so those entitlements can no longer download the revoked bytes.
- If another published release exists, the listing remains visible and catalogue selection falls back to the newest remaining published release. If no published release remains, the listing is hidden.
- The action records an audit event with the release ID and required reason. No artifact bytes are modified or deleted; no migration is required.
- Added API integration coverage for role-protected revocation, audit reason, fallback to the previous release, blocking an existing entitlement from downloading the revoked release, and duplicate-revocation conflict.
- **Verification:** source and test changes are committed, but the new test has not been executed in this session. No new CI pass is claimed. Run the API test project locally and then rerun hosted CI when runner initialization is restored.
- Commits: `2570d5a31594ee75139f4922783ba67284a6a731`, `b3cddc067d110b52d754ad846e013aff1a055272`, `e7ed578de80c96baadc69c822729bfc12e3cb5e8`.


## MVP-5 follow-on — release revocation persistence and listing takedown reports (2026-11-15)

- Corrected the release lifecycle database constraint to permit the `revoked` state used by moderator release revocation. Added migration `20261115100000_AllowRevokedProductReleases` and synchronized the EF model snapshot. Without this migration, the revocation endpoint would have failed at database persistence.
- Added authenticated buyer reporting for published free listings: security, infringement, misleading, privacy or other. Reports require bounded details, are persisted with reporter/product references, and create an audit event. A reporter cannot create a second pending report for the same listing.
- Added moderator report queue with status filtering and bounded pagination, plus decisions to resolve, dismiss or suspend a listing. Suspension hides the listing immediately; the decision and reason are audited.
- Added an API integration test for authenticated report submission, duplicate pending-report rejection and audit persistence.
- Migrations: `20261115100000_AllowRevokedProductReleases`, `20261115110000_AddMarketplaceListingReports`.
- **Verification:** implementation and test source committed; no build, migration execution or test run is claimed. Run API integration tests and migrations together during the next consolidated validation pass.

- Completed the buyer and moderator UI surface for reporting: product detail now provides a bounded concern form; the Admin Portal has a role-gated Safety reports tab with pending/resolved/dismissed filtering and resolve/dismiss/suspend actions.
- Admin product review now includes the exact latest release ID and a dedicated “Revoke latest release” action; this avoids revoking a product by slug or accidentally targeting a different version.
- Added integration test coverage for moderator suspension from a report, alongside the buyer report submission test.

- Hardened report intake with a PostgreSQL partial unique index allowing only one pending report per reporter/listing while permitting a new report after resolution; the same constraint is represented in the EF model snapshot and migration.
- Listing suspension now notifies the publisher through the existing notification store. Admin review includes exact-release revocation, avoiding ambiguous product-level targeting.
