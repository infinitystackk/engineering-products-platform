# Implementation Ledger

Last updated: 2026-11-07

This ledger tracks verified integration state. Code on a feature branch is not considered integrated until its PR is reviewed, CI passes, and it is merged into develop.

## Governing references

- Specification: PROJECT_SPECIFICATION.md
- Detailed repository baseline and historical audit: PROJECT_AUDIT.md
- Current status: ../IMPLEMENTATION_STATUS.md
- Next action: ../NEXT_TASK.md

## Current branch and PR state

| Item | State | Notes |
|---|---|---|
| develop | Integration branch | Current integration target; do not merge to main automatically |
| main | Stable branch | No changes authorized |
| PR #10 | Closed without merge | Branch codex/multicloud-infra-factory preserved; identity/workspace work reused selectively; unique IaC generator remains unintegrated |
| PR #11 | Merged | Product Factory publishing foundation |
| PR #12 | Open/draft | Original audit ledger branch preserved |
| PR #13 | Merged | Configurable Compose host ports |
| PR #15 | Merged | CI run 42361445819 passed; squash-merged into develop as 51aa914f20f64a1c42ff320a8d500ee698db88e2 |
| PR #16 | Merged | Shared identity, tenant/workspace, secrets, integrations, jobs, approvals, notifications and artifact-registry foundation; merge commit 874d2e551d635a83cc7a9c84a5631e6055998b42 |
| PR #17 | Open | Documentation/status update PR; preserve pending review |
| PR #18 | Open/draft | Prompt 09 User Portal foundation; exact head 384fd1411192cfb0beaefdb44539626af886c4ec; hosted CI passed; awaiting review/merge |
| feat/shared-platform-foundation | Implementation candidate | Prompts 02-08 slices; hosted CI and merge pending |

## Milestone ledger

| Prompt | Capability | Status | Evidence / outstanding work |
|---|---|---|---|
| 00 | Repository recovery and integration | Partial | PR #13 resolved; PR #10 closed unmerged. Preserve branch and remaining IaC generator work. |
| 01 | Local integrated environment | In progress | Separate PR #15; verify latest CI and Compose demo before marking complete. |
| 02 | Identity and access foundation | Candidate implemented | Development/Testing local password sessions, HttpOnly cookie, external bearer compatibility, rate limiting. Production OIDC onboarding, email verification, recovery, MFA, refresh/revocation remain. |
| 03 | Tenant/project/environment foundation | Candidate implemented | Tenant-scoped project/environment APIs and cross-tenant negative tests. Current user model supports one tenant; multi-organization membership and full scoped RBAC remain. |
| 04 | Integration Hub | Candidate implemented | Tenant-scoped provider configuration references secret IDs. Live provider adapters, OAuth and connection verification remain. |
| 05 | Secrets and configuration | Candidate implemented | AES-256-GCM vault, metadata-only API and tenant isolation. External secret stores, rotation and key lifecycle remain. |
| 06 | Workflow orchestration and job engine | Candidate implemented | Versioned workflow definitions, persisted jobs, bounded in-process queue, hosted worker, pending-job startup recovery. Current workflow action is notification creation; distributed durable queue and atomic leases remain. |
| 07 | Approval, policy, audit, notification | Candidate implemented | Tenant-admin approval requests, no self-approval, audit events, in-app notifications and deterministic baseline policy. Configurable policy-as-code and email/webhook delivery remain. |
| 08 | Artifact and package registry | Candidate implemented | Tenant-scoped private filesystem uploads, immutable tenant/name/version metadata, SHA-256 verification and authorized downloads. Production object storage, signed URLs, retention and scanning remain. |
| 09 | User Portal foundation | Implemented on PR #18; integration pending | Account UI reuses existing identity/session and workspace APIs; profile updates and vendor onboarding persist through API; vendor request never grants a role. CI on exact head passed: frontend typecheck/build/8 Playwright tests and API/PostgreSQL/migrations/75 API tests/worker/integrated Compose smoke. Production OIDC, email verification/recovery, refresh/revocation and broad membership/RBAC remain Prompt 17. |

## Feature branch implementation details

Branch: feat/shared-platform-foundation-review  
Base commit after PR #15 reconciliation: 51aa914f20f64a1c42ff320a8d500ee698db88e2

Additive migrations introduced on this branch:
- 20261107100000_AddPlatformIdentity
- 20261107120000_AddTenantWorkspaces
- 20261107150000_AddIntegrationAndSecretVault
- 20261107160000_AddWorkflowJobsApprovalsNotifications
- 20261107170000_AddTenantArtifactRegistry

Tests added:
- Identity registration, real local cookie authentication, bearer precedence, tenant workspace isolation and anonymous access.
- Secret encryption and metadata-only responses.
- Integration secret-reference tenant isolation.
- Workflow execution and persisted notification result.
- Approval separation-of-duties and decision notification.
- Baseline production policy decision.
- Artifact checksum and cross-tenant download denial.

Verification is pending. Do not mark these milestones Complete until hosted CI verifies compilation, migration application, API tests, worker execution and integrated Compose smoke on the exact reconciled PR head.

## Global implementation rules

- Reuse completed code; do not recreate existing features.
- Keep the modular monolith unless an ADR justifies service extraction.
- Use additive migrations and preserve existing data.
- Enforce tenant and role authorization server-side.
- Do not expose plaintext secrets or permanent public artifact URLs.
- Never execute untrusted product uploads in the API process.
- Keep payments sandbox-only and cloud provisioning approval-gated.
- Never force-push, reset, clean, delete branches or merge into main without explicit approval.
- Record only tests and CI results actually executed and observed.


## Prompt 09 — User Portal implementation and verification

- Feature branch: `feat/user-portal-foundation`
- Pull request: [#18](https://github.com/Ravi-kumar532/engineering-products-platform/pull/18), draft, base `develop`.
- Exact verified PR head: `384fd1411192cfb0beaefdb44539626af886c4ec`.
- Reused the account-portal and tenant workspace-manager implementation from the preserved PR #10 branch instead of recreating it. The API identity/session and workspace foundations are from merged PR #16.
- Added authenticated `PUT /api/identity/profile`; user and tenant IDs come from validated claims, and successful changes create an audit event.
- Added authenticated `GET/POST /api/identity/vendor-onboarding`; requests are persisted in the existing approval-request store, are scoped to the requesting subject and tenant, and create an audit event. A pending/approved application cannot be resubmitted; rejected requests may be resubmitted. This operation does not grant vendor privileges.
- Added allowlisted same-origin identity/workspace BFF routes. They forward the HTTP-only cookie, restrict paths/methods and correctly preserve 204 responses.
- User Portal includes public storefront entry, account register/login/logout, profile settings, workspace/project/environment context, vendor request/status, responsive loading/error/signed-out states and account light/dark theme. `apps/web` is independently containerized via its own Dockerfile and Compose `web` service; Admin Portal remains a separate future application in Prompt 10.
- API integration tests cover profile persistence, vendor request persistence/status, audit events and anonymous denial. Hosted API run [42365165817](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165817): all 8 migrations applied to a clean CI database; 75 API tests passed; API container smoke, integrated demo smoke and worker validation passed.
- Hosted frontend run [42365165804](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365165804): TypeScript typecheck, production build and all 8 Playwright tests passed, including the account UI journey (identity API mocked for the standalone frontend test; API persistence is verified separately by the API integration suite).
- Duplicate push-triggered API run [42365162429](https://github.com/Ravi-kumar532/engineering-products-platform/actions/runs/42365162429) also completed successfully on the same exact head.
- An earlier Playwright run exposed that the standalone frontend workflow has no live API; the account UI test was corrected to use deterministic API mocks. The real API persistence and authorization behavior remains covered by API integration tests.
- PR #18 remains draft and is not merged. Treat Prompt 09 as implemented on the feature branch but not yet integrated into `develop`. No production OIDC provider is configured; local password registration/login remain Development/Testing-only.