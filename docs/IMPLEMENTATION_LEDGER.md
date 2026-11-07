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
| feat/shared-platform-foundation | Implementation candidate | Prompts 02-08 slices; hosted CI and merge pending |

## Milestone ledger

| Prompt | Capability | Status | Evidence / outstanding work |
|---|---|---|---|
| 00 | Repository recovery and integration | Partial | PR #13 resolved; PR #10 closed unmerged. Preserve branch and remaining IaC generator work. |
| 01 | Local integrated environment | Complete | PR #15 merged after all CI checks passed; Compose config, database startup and integrated demo workflow verified. |
| 02 | Identity and access foundation | Implemented; CI passed; integrated | Development/Testing local password sessions, HttpOnly cookie, external bearer compatibility, rate limiting. Production OIDC onboarding, email verification, recovery, MFA, refresh/revocation remain. |
| 03 | Tenant/project/environment foundation | Implemented; CI passed; integrated | Tenant-scoped project/environment APIs and cross-tenant negative tests. Current user model supports one tenant; multi-organization membership and full scoped RBAC remain. |
| 04 | Integration Hub | Implemented; CI passed; integrated | Tenant-scoped provider configuration references secret IDs. Live provider adapters, OAuth and connection verification remain. |
| 05 | Secrets and configuration | Implemented; CI passed; integrated | AES-256-GCM vault, metadata-only API and tenant isolation. External secret stores, rotation and key lifecycle remain. |
| 06 | Workflow orchestration and job engine | Implemented; CI passed; integrated | Versioned workflow definitions, persisted jobs, bounded in-process queue, hosted worker, pending-job startup recovery. Current workflow action is notification creation; distributed durable queue and atomic leases remain. |
| 07 | Approval, policy, audit, notification | Implemented; CI passed; integrated | Tenant-admin approval requests, no self-approval, audit events, in-app notifications and deterministic baseline policy. Configurable policy-as-code and email/webhook delivery remain. |
| 08 | Artifact and package registry | Implemented; CI passed; integrated | Tenant-scoped private filesystem uploads, immutable tenant/name/version metadata, SHA-256 verification and authorized downloads. Production object storage, signed URLs, retention and scanning remain. |

## Feature branch implementation details

Integrated by PR #16 squash commit: 874d2e551d635a83cc7a9c84a5631e6055998b42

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

Verification passed on PR head a139da1b8b1e0a512dfaf18287e1206ef138c71e: PostgreSQL migrations applied, API tests 73/73 passed, worker build passed, API container and smoke endpoints passed, and integrated Compose demo/storefront/catalogue/workspace smoke passed.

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
