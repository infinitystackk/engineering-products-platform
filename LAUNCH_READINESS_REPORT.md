# Marketplace Launch Readiness Report

**Assessment date:** 2026-11-26
**Current decision:** **BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP and BLOCKED_BY_TECHNICAL_FAILURE — not deployed or live.** The owner accepted the AWS scenario estimates and selected the $59.19/month small-launch planning model; the former $25 guard is superseded. Older free-tier decision history below is not current. See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md).
**Product development:** Frozen for this milestone. No new engineering product was started.

## AWS production implementation superseding prior deployment assessment — 2026-11-27

The latest owner instruction accepts AWS Mumbai cost scenarios and selects small-launch ($59.19/month including GST planning), with $129.26 as upper planning reference. The old $25 cap is superseded; AWS is not blocked by that cap. Deployment remains blocked by external account setup and technical gaps. No resource was provisioned. See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md) for exact setup and launch gates.

## Latest execution update — 2026-11-26

### Cloud free-tier execution update — 2026-11-26

The requested AWS/GCP selection found no provider that can meet the whole application requirement under a durable, perpetual $0 India-region architecture. GCP Cloud Run compute is available in Mumbai within documented free quotas, but Cloud SQL for PostgreSQL has no perpetual free tier and GCS storage free use is restricted to US regions. AWS Free plan is temporary (six months or credits exhausted) and closes unless upgraded. Neon Free is a separately identified external option (1 GB Postgres, 100 CU-hours/project/month, 5 GB object storage, 5 GB transfer; nearest listed region Singapore; one manual snapshot, limited six-hour recovery, no SLA); the owner authorized its evaluation on 2026-11-26, but no project is configured and Cloud Run-to-Neon network transfer can be billable. No option was provisioned. Exact official limits and local prerequisites are recorded in [DEPLOYMENT.md](DEPLOYMENT.md).

`gcloud`, `aws`, Terraform, Docker and provider credentials are absent. The current API persists artifacts on local filesystem paths and has no GCS/S3 adapter. No infra or deploy workflow was generated because doing so before a viable DB/artifact choice would imply a production architecture that violates the stated cost/durability constraints. Final task status: **`BLOCKED_BY_COST_REQUIREMENT`**; overage charges also cannot be technically capped by free-tier budgets.


This update supersedes older statements below that the scanner, Playwright browser, npm audit, current-source API runtime, or full API test database were unavailable. It records checks completed after the original audit; it does not represent production approval.

- **Malware:** Installed ClamAV 1.5.5 with official signature database `28194` dated 2026-11-25 11:56:59 UTC. The harmless EICAR fixture was detected by the real scanner. All seven current delivery candidates were scanned as their actual ZIP and extracted package tree. Both targets returned `PASSED` with matching before/after SHA-256 for every archive; the exact archive hashes remain listed in the portfolio table. Evidence is timestamped in each acceptance JSON. Five Python package reports are `ACCEPTED`; AI & Data v1.0.2 and ADO Variable Search v1.0.7 remain `PARTIAL` for external execution/identity checks. Historical ADO versions were left intact and are not release candidates.
- **Product Factory:** The no-database verifier accepted all seven current candidates, including exact ZIP, SPDX/SHA, metadata, documentation, acceptance-report and clean-scan evidence checks. This does not register or publish them.
- **API:** Built/tested current .NET 10 source against disposable local PostgreSQL: 83/83 tests passed. Current-source Kestrel runtime returned `/health/live` 200 and owner/reviewer routes 401 when unauthenticated; responses included `nosniff` and `DENY` headers. Authenticated owner creation/upload/submission and tenant isolation are covered by the API integration suite; no production identities were used.
- **Browser:** Playwright Chromium 141 ran the desktop/mobile suite: 19 passed, 1 intentionally skipped (the isolated unavailable-API case). That case was run separately and passed 1/1. The suite covers private-candidate privacy, signed-out owner/reviewer views, catalogue filters, route links, responsive discovery and security headers.
- **Dependencies and frontend:** Full `npm audit` including dev dependencies reported zero vulnerabilities. `npm run lint` and optimized `npm run build` passed.
- **Shared standards:** 41/41 shared standards/SBOM tests passed, including EICAR, stale signatures, target changes during scan, quarantine, fail-closed publication, and archive safety.

### Remaining release blockers

- No production host/project, URL, owner-selected budget, release owner, production secrets, OIDC identity provider, independent reviewer/publisher IDs, or protected deployment environment is configured. No production resources were provisioned.
- The application still uses local filesystem artifact storage; production private object storage and its authorization adapter are not implemented. Database and artifact backup/restore, monitoring/alerting, incident response, migration recovery and rollback have not been exercised.
- The root Azure deployment stage is fail-closed but is not a deploy workflow. Terraform, Docker and Helm CLIs were unavailable for production-infrastructure validation. No external deployment or health check occurred.
- Production login/registration and live payment remain deliberately disabled. Successful current-source local tests do not configure production auth, payments or reviewer/publisher authority.
- AIOps remains one offline candidate; AI & Data's other three domains have no installable solution. The two partially accepted packages retain external CI/identity evidence gaps. Every package remains private, and no review/publisher decisions were made.

**Current deployment blocker:** `BLOCKED_BY_COST_REQUIREMENT`, as summarized above. Production technical controls remain incomplete as additional launch blockers; no deployment is authorized or configured.

## Decision and publication policy

All seven current package versions have clean, current ClamAV evidence. Five package reports are `ACCEPTED`; AI & Data v1.0.2 and ADO Variable Search v1.0.7 remain `PARTIAL` for remote pipeline/identity evidence. No candidate is registered, reviewed, approved, or published. The marketplace review source independently requires passing archive validation, current hash-bound malware evidence and tests before approval, followed by separate publisher authorization and artifact hash verification.

The code supports restricted candidate review for authenticated, configured reviewer identities. The policy does not authorize an unauthenticated public catalogue of private candidates. The old `/devops` and `/ai-data` pages exposed candidate metadata even though they offered no candidate ZIP download. This milestone now redirects `/devops` to the published catalogue and limits `/ai-data` to product-domain availability; it does not expose candidate names, source paths, versions, or artifacts. Owner and reviewer operations remain in authenticated workflows.

Product Factory's no-database verifier is package-integrity evidence only. It is not product registration, security approval, reviewer approval, publication, or authorization to distribute.

## Launch portfolio

| Product / candidate | Current artifact | Verified evidence | Missing release evidence / decision |
|---|---|---|---|
| Engineering Issue Triage CLI | `1.0.0`; ZIP SHA-256 `ae80f8b4c3ece262995cad424da81e9539698fb65bd30987963e4f1097e78742`; SPDX 2.3 SBOM present | `ACCEPTED`; extracted package and no-database verifier passed; ClamAV ZIP/tree scan passed with matching before/after hashes | Private; not registered, reviewed, approved, or published. |
| Credential Tripwire | `1.0.0`; ZIP SHA-256 `0f212c7bf687877aed31441b266f146e936ad873b1af8aebcb3cc44e7c95661d`; SPDX SBOM present | `ACCEPTED`; extracted package and no-database verifier passed; ClamAV ZIP/tree scan passed with matching before/after hashes | Product heuristic is not the platform malware scanner. Private; no approval/publication. |
| Image Baseline Guard | `1.0.0`; ZIP SHA-256 `f6d42dc0e138c0a9cb24cc7a700b20c22b5a06710252a0eeed2abd1d69705d54`; SPDX SBOM present | `ACCEPTED`; extracted package and no-database verifier passed; ClamAV ZIP/tree scan passed with matching before/after hashes | Limited Dockerfile parser is not a build/container security scanner. Private; no approval/publication. |
| Service Readiness Probe | `1.0.0`; ZIP SHA-256 `db25d2e99565b4920b3ec8840efadf7ce02533383151ad5065bd1badbd246389`; SPDX SBOM present | `ACCEPTED`; extracted package and no-database verifier passed; ClamAV ZIP/tree scan passed with matching before/after hashes | One-shot endpoint probe only. Private; no approval/publication. |
| Environment Contract Auditor | `1.0.0`; ZIP SHA-256 `b7408a9ca41115d7a18079d1e30e59a8b5a521380057849cd2945494c2b432d1`; SPDX SBOM present | `ACCEPTED`; extracted package and no-database verifier passed; ClamAV ZIP/tree scan passed with matching before/after hashes | Checks a dotenv subset, not semantic config correctness. Private; no approval/publication. |
| Engineering AI & Data / AIOps Signal Analyzer | `1.0.2`; ZIP SHA-256 `11ffc071a6f3c9043fd2752d83ba07bd683959858cbe685efd1f486149372551`; SPDX SBOM present | `PARTIAL`; extracted package tests/smoke and no-database verifier passed; ClamAV ZIP/tree scan passed with matching before/after hashes. Offline CSV analysis only. | Azure pipeline execution `NOT_VERIFIED`; MLOps, LLMOps and DataOps have no installable solutions. Private; no approval/publication. |
| Azure DevOps Pipeline Variable Search | `1.0.7`; ZIP SHA-256 `e9321092795b4e6236409836186e8be508548f94f6ec361043324a9b6ba5827a`; SPDX SBOM present | `PARTIAL`; Pester 18/18, PSScriptAnalyzer zero Error/Warning findings, extracted package checks and no-database verifier passed; ClamAV ZIP/tree scan passed with matching before/after hashes | Remote CI and real-organization authentication `NOT_VERIFIED`. Private and unpublished. |
| Sample Cloud Foundation (demo seed) | `1.0.0`; five-document ZIP; SHA-256 `408ccf82de5fd113aa6aa9f17fa167abcf5e57284017931a39da2c93021eed11`; CRC check passed | Present only as the seeded local Development catalogue item; About content, version and digest rendered in the local UI | No shared acceptance report, SPDX SBOM, malware scan, approval record, compatibility statement, license, or release notes. Its `$49 USD` demo price is not a production offer. **Not eligible for launch.** |
| Multi-Cloud Infrastructure | Azure, AWS and GCP Terraform network-baseline source modules; no release package | Source and provider-specific modules exist; no provider apply was performed | No independent product package/manifest, release SBOM, package acceptance, malware scan, approval, or publication. Terraform CLI was unavailable locally for current fmt/init/validate. It must not be marketed as a production-ready infrastructure product. **Not eligible.** |
| Other portfolio entries | DBOps, ArgoCD/GitOps, Helm, Monitoring, and roadmap/foundation cards | UI labels most areas as planned or limited foundations | Not installable release packages; no package acceptance or publication evidence. **Not eligible.** |

All seven current delivery-candidate ZIPs have matching acceptance/SBOM evidence and passed the Product Factory **no-database** verifier. All seven archive and extracted-tree scans passed with zero detections. Five reports are `ACCEPTED`; AI & Data and ADO are `PARTIAL` due to external pipeline/identity evidence. Older ADO ZIPs remain intact and are not the current candidate. None is approved for public distribution.

## Frontend and product discovery

- The local browser rendered the homepage, product portfolio, published catalogue, About page, account page, console, AI & Data domain page and the published sample product detail. The public catalogue returned one item: Development-seeded Sample Cloud Foundation.
- Search, category, currency/price-sort and no-result queries returned expected results from the current local catalogue API. Product detail shows version, date, price, About content and the artifact digest.
- The shared `ProductAbout` component renders the published product description under an accessible About heading. The Azure DevOps manifest About content is no longer exposed publicly while its release is private.
- `/ai-data` identifies the four domains and states that no release is public. `/devops` redirects to `/catalogue`. The portfolio describes the DevOps/IaC foundations without claiming production-ready cloud deployment.
- The local product detail explicitly says compatibility, license terms and release notes are absent and that production checkout/download is unavailable. Those gaps remain launch blockers.
- CSS contains responsive breakpoints for phone/tablet layouts. The latest Chromium 141 Playwright run verified desktop and mobile discovery; see the execution update and verification table above. Earlier manual inspection was desktop only.
- Frontend `npm run lint` and `npm run build` passed after the candidate-privacy changes. A UI/API liveness page reports the locally running Development API and seeded database available; this is not a production or external health check.

## Backend, access and lifecycle review

- Catalogue APIs select published listings/releases only. The current-source runtime returns 404 for the two private candidate slugs. Unauthenticated local requests to Development download and Product Factory draft endpoints returned 401.
- The source restricts owner workflows to authenticated tenant administrators and scopes records to the owner tenant. Reviewers and publishers use separate configured user-ID allowlists; approval requires archive, malware and test evidence; publication requires approval, a separate publisher identity, and a matching artifact hash. Audit events are written for lifecycle decisions and download outcomes.
- The source limits registration and password login to Development; production returns 503 until an identity provider is configured. Sessions use short-lived JWTs in HTTP-only, SameSite=Strict cookies. Review and publisher allowlists are empty in checked-in configuration. No production OIDC/SSO, customer identity operations, or production role provisioning is available.
- Production checkout and downloads return 503. Development purchase and download code is simulation-only, requires an authenticated user and active release entitlement, and verifies the artifact digest. The current test host passed three filtered API tests for unauthenticated Product Factory denial and production checkout/login fail-closed behavior using a dummy database connection string (3/3); no database connection was made.
- The initial in-app API was stale. A current-source API build on the isolated disposable PostgreSQL database passed 83/83 integration tests; Kestrel verified `/health/live` 200 and returned 401 (not 404) for unauthenticated owner/reviewer routes. Authenticated owner lifecycle and tenant isolation passed in the integration suite. No production identity was used.

## Security and operational blockers

- ClamAV is installed locally; all seven current exact candidate versions have clean archive and extracted-tree evidence. There is no exception to rescan changed packages or require separate review/publisher decisions.
- A full online `npm audit` including production and development dependencies reported zero vulnerabilities. Existing package SBOMs inventory source archive files, not full platform/runtime dependency closure.
- No configured production host/project, container registry, production secret manager, TLS ingress, production OIDC, object storage, payment provider, or cloud networking exists in the repository. The demo Compose stack is loopback-bound and runs Development configuration.
- There is no verified database/artifact backup and restore process, migration rollback procedure, production monitoring/alerting, incident response, or deployment rollback. The root Azure pipeline's fake-success step was changed to fail explicitly until a deployment target and provider task are configured. It is still not a release workflow.
- Local source API, disposable PostgreSQL, frontend browser and candidate scans were verified as recorded above. No production API/database, production logs, external host, public endpoint, or production artifact access was verified.
- The About page displays “1M+” downloads and “100+” services delivered. No evidence or attribution for these numbers was found in the repository; obtain owner evidence or remove/correct them before public release.

## Verification summary

| Check | Result |
|---|---|
| Frontend TypeScript/lint and optimized build | Passed |
| Playwright desktop/mobile suite | 19 passed, 1 offline-backend case run separately and passed 1/1 |
| PowerShell ADO candidate tests / analyzer | Pester 18/18; PSScriptAnalyzer zero Error/Warning findings |
| Shared solution standards tests | 38/38 passed |
| Product Factory package-only verifier | Accepted seven delivery candidates; not a release/approval check |
| Shared standards tests after deployment-gate regression coverage | 39/39 passed |
| Three source API auth/fail-closed tests | 3/3 passed with dummy connection-string registration; no database access |
| API/PostgreSQL integration and current-source owner/reviewer runtime | 83/83 tests passed; current-source route probes returned health 200 and unauthenticated owner/reviewer 401 |
| Current package malware scan | ClamAV archive and extracted-tree scans passed 7/7 with exact before/after ZIP hash binding; historical versions not scanned |
| Full npm dependency audit | Passed; zero vulnerabilities across prod and dev dependencies |
| Production deployment/external health | Not configured or performed |

## Release decision

**Do not publish any existing package and do not describe the marketplace as live.** The only catalogue item seen in the local Development stack is a demo seed without full package/security/release evidence. A hosting owner must choose/provide the production project, URL and budget boundary; configure production identity/secrets and reviewer/publisher authorities; and authorize deployment. Production OIDC, durable object storage, backups/restore, operational monitoring and rollback are still technical implementation gaps. Scan evidence clears only the seven exact package versions already measured; rescan any changed artifact. Complete those controls and separate reviewer/publisher decisions, deploy through a protected workflow, and verify the public endpoint before considering launch complete.

Repository state at audit: branch `main`, two commits ahead of `origin/main`; existing modified/untracked worktree preserved. No commit, push, publication, database mutation, or deployment was performed.


### AWS deployment milestone update — 2026-11-26

Historical AWS assessment; current owner-approved operating model is small-launch at about USD 59.19/month. Terraform/account access is unavailable locally; NuGet restore failed, and migration/user bootstrap, production identity, live S3/worker integration, and protected release/rollback remain incomplete. No AWS resources were provisioned. See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md).
