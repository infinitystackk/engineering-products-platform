# Integration Matrix

Statuses describe code and evidence in this repository. `CONFIGURATION_REQUIRED` means a supported adapter exists but needs external configuration; it is not used as a euphemism for an adapter that has not been built.

| Integration | Status | Evidence / boundary |
|---|---|---|
| PostgreSQL platform database | Current-source local integration verified; production not configured | Disposable PostgreSQL migrations and all 83 API integration tests passed. Current-source Kestrel returned `/health/live` 200 and signed-out owner/reviewer endpoints 401. No production DB was contacted. |
| GitHub public issue search | Limited, previously exercised | Product Factory search fetches public GitHub issues; no authenticated repo operations or webhook. |
| GitHub Actions | Repository workflows plus static checks; no runtime connector | YAML, permissions, action pinning, commands and triggers are inspected. One mutable action tag is warned; remote run status is not queried by the platform. |
| Azure DevOps | Read-only solution source and CI templates added; external integration not verified | The Azure DevOps Pipeline Variable Search calls Core Projects, Build Definitions, Distributed Task Variable Groups, and optional Git Items REST API 7.1. PowerShell 7.7.0 Pester tests (18/18) and PSScriptAnalyzer (three files, zero Error/Warning findings) passed locally. No real organization authentication or remote workflow run was performed. The repository pipeline's fake-success deployment step was replaced with an explicit failure until an approved target/provider task exists; no remote run occurred. |
| AWS | Not implemented as a live connector | Limited text generation/plan validation; no account auth, inventory, plan, or apply. |
| Microsoft Azure | Not implemented as a live connector | Limited text generation/plan validation; no subscription connection or ARM operation. |
| Google Cloud | Not implemented as a live connector | Limited plan declaration; no account connection or cloud API. |
| Kubernetes | Not implemented | No cluster credentials, API client, inventory, or operations. |
| ArgoCD | Not implemented | No API adapter or deployment history. |
| Helm repositories / OCI | Not implemented | No chart fetch/render/install/upgrade adapter. |
| Prometheus / Grafana | Not implemented | No metrics query or dashboard integration. Console charts are illustrative demo data and not operational telemetry. |
| OpenTelemetry / Loki / Tempo / Jaeger | Not implemented | No collector, log, trace, or alert backend. |
| MLflow | Not implemented | No experiment or model registry adapter. |
| Model providers | Not implemented | No provider keys/configured API; documentation is not a working connector. |
| Customer-managed PostgreSQL | Not implemented | Platform DB connectivity does not provide customer connection profiles or database operations. |
| Shared solution acceptance framework | Implemented locally; partial coverage | Versioned v1 solution/report contracts, IAM/IaC/CI/observability/security/ZIP/SBOM checks, clean-venv package tests, and Product Factory report verification. Provider-specific tools and external checks remain `NOT_VERIFIED`. |
| Azure DevOps Pipeline Variable Search | Package validated; private and unpublished | v1.0.7 extracted tests passed (18/18), PSScriptAnalyzer reported zero Error/Warning findings, ClamAV scanned archive and extracted tree with matching before/after hash, and the .NET 10 no-database Product Factory verifier accepted its evidence. Acceptance is `PARTIAL`; remote CI and real organization authentication remain `NOT_VERIFIED`. No registration or publication occurred. Its old public detail route redirects to the published catalogue. |
| Malware/security scanner | ClamAV configured locally and enforced fail-closed in package acceptance; production scanner service not configured | ClamAV 1.5.5/signature DB 28194 (2026-11-25) scanned all seven current candidate ZIPs and extracted trees; all seven passed with exact hash binding. Real EICAR detection and stale/error/changed-target cases are tested. Re-scan changed packages before approval. |
| Payment provider | Not configured | Development checkout is simulated; no payment request or real transaction is made. |

No external account or production connectivity is claimed. Each future adapter needs a secret-safe configuration flow, connection/permission test, timeout/error behavior, audit event, and contract tests before it can be marked configured.

## Marketplace release execution update — 2026-11-26

- Full npm audit (production and development dependencies) reported zero vulnerabilities.
- Playwright ran on Chromium 141: 19 desktop/mobile tests passed, 1 offline-backend test was skipped in the full run and passed 1/1 in its isolated run.
- Shared solution standards suite passed 41/41. Product Factory's no-database verifier accepted all seven latest delivery candidates with `malware-scan=passed`.
- Five Python delivery candidates have `ACCEPTED` reports. AI & Data v1.0.2 and ADO Variable Search v1.0.7 remain `PARTIAL` for pipeline/identity evidence.
- Production remains blocked: no host/project, OIDC, production secrets/role identities, durable object storage adapter, backup/restore validation, monitoring/incident response, or verified deployment/rollback workflow is configured.


## AWS/GCP free-tier deployment assessment — 2026-11-26

| Area | Result | Evidence / boundary |
|---|---|---|
| Google Cloud Run | Technically suitable container compute; not selected | Mumbai `asia-south1` is Tier 1. Request/CPU/memory and Jobs have monthly free quotas, but Cloud Run requires a billing account and offers no hard spend ceiling. |
| Google Cloud PostgreSQL | No perpetual free managed database | Cloud SQL PostgreSQL charges for instance resources/storage; trial credits are temporary and excluded. |
| Google Cloud package storage | Free tier region mismatch | Cloud Storage's free storage quota is limited to US regions, not India. No current GCS adapter exists in API source. |
| Google Artifact Registry / secrets / logs | Limited free quotas only | Artifact Registry 0.5 GB; Secret Manager 6 active versions and 10,000 accesses; Cloud Logging 50 GiB/project/month. Overage is billable. |
| AWS Free plan | Rejected for ongoing hosting | Current free account plan expires after six months or exhausted credits and then closes unless upgraded. PostgreSQL service eligibility is temporary. |
| External PostgreSQL/object storage | Neon Free evaluation authorized; not configured | Perpetual plan lists 1 GB Postgres, 100 CU-hours/project, 5 GB S3-compatible object storage and 5 GB transfer; Singapore is nearest listed region, with one manual snapshot, limited 6-hour instant recovery, and no SLA. The owner authorized the Neon option on 2026-11-26, but no project is configured; potentially billable GCP-to-Neon transfer remains unauthorized. |
| Cloud account access | Unavailable locally | `gcloud`, `aws`, Terraform and Docker are not installed; Google ADC and AWS credential/config files are absent. No project, region eligibility, billing state, federated principal, or external health check can be verified. |

**Historical provider status:** The Neon/GCP evaluation below predates the owner's AWS selection and is retained as decision history. Current status is `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` and `BLOCKED_BY_TECHNICAL_FAILURE`; AWS CLI/account context is unavailable and technical readiness gaps remain. See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md).


## AWS Production deployment — 2026-11-26

| Integration | Status | Evidence / boundary |
|---|---|---|
| AWS Mumbai infrastructure | `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` + `BLOCKED_BY_TECHNICAL_FAILURE` | Terraform implementation is present for Amplify, private RDS, Lambda, API Gateway, S3, IAM/OIDC roles, alarms and budget alerts. No AWS CLI/account role, Terraform validation or apply. |
| .NET 10 Lambda and RDS IAM | `NOT_VERIFIED` | Hosting and periodic Npgsql token-refresh adapters added; NuGet restore failed offline, and no RDS IAM database user/bootstrap exists. |
| S3 artifact storage | `PARTIAL` | Private S3 path, SSE-S3, hash verification and two-minute entitlement-gated presigned downloads added. Review/publish promotion and ClamAV storage workflow are not connected. |
| Frontend | `LOCAL_BUILD_PASSED`, external pending | Amplify monorepo config is present; `npm run lint` and `npm run build` pass locally. Playwright Chromium is missing, no Amplify repository connection exists, and no external smoke test has run. |
| AWS budget | `WITHIN_ACCEPTED_PLANNING_MODEL` | Accepted estimate: USD 59.19 small-launch and USD 129.26 high-usage including GST planning. These are estimates, not a hard spend cap. |

See [AWS_PRODUCTION_DEPLOYMENT_REPORT.md](AWS_PRODUCTION_DEPLOYMENT_REPORT.md). No resource was provisioned.
