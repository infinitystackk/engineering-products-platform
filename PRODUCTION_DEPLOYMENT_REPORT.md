# Production Deployment Report

**Current status: `BLOCKED_BY_EXTERNAL_ACCOUNT_SETUP` and `BLOCKED_BY_TECHNICAL_FAILURE` — no cloud deployment performed.** The owner has accepted the AWS cost scenarios, selected small-launch ($59.19/month including GST planning), and superseded the earlier $25 cap. See the current [AWS execution report](AWS_PRODUCTION_DEPLOYMENT_REPORT.md). Historical free-tier analysis below is retained as background only.

## Latest execution update — 2026-11-26

Current-source local verification now passes: API/PostgreSQL 83/83; current-source `/health/live` 200 and signed-out owner/reviewer 401 with security headers; Playwright desktop/mobile 19 passed, plus the isolated offline-backend case 1/1; shared standards 41/41; full npm audit zero vulnerabilities; ClamAV archive-and-extracted-tree scan 7/7 clean with before/after ZIP hash binding; Product Factory no-database verification 7/7 accepted. The harmless EICAR fixture was detected. No candidate was registered or published.

No production environment was created or provisioned, and no Docker/Terraform deployment was validated. Azure is out of scope. GCP Cloud Run compute can be free within quota in Mumbai, but the GCP free Cloud Storage region set excludes India and Cloud SQL for PostgreSQL has no perpetual free instance. AWS's current Free account plan is time-limited and closes after six months or exhausted credits. The separate Neon Free Postgres/Object Storage option was authorized by the owner on 2026-11-26 and creates cross-cloud egress/region/recovery constraints. The API's filesystem artifact storage has no GCS/S3 adapter. No provider was selected, no infrastructure was implemented or provisioned, and no live URL exists. Status: `BLOCKED_BY_COST_REQUIREMENT`.

## Target and configuration audit

- No AWS/GCP project or provider deployment configuration was found in this checkout. Azure is explicitly out of scope for the current task.
- [docker-compose.demo.yml](docker-compose.demo.yml) is a local demo: the web/API ports bind to loopback, API environment defaults to Development, local bind mounts hold artifacts, and a one-shot migration/seed sequence populates demonstration data. It is not production hosting.
- `.env.example` contains explicit local-only placeholders. It does not establish a production secret store. Checked-in API configuration has empty reviewer and publisher allowlists.
- The root Azure DevOps pipeline remains a fail-closed development gate and is not used for this AWS/GCP task. No AWS/GCP workload identity federation, protected environment, TLS, registry or rollback is configured/verified.
- This machine has no Docker CLI. No paid service was selected, provisioned, or purchased.

## Local runtime evidence

In-app browser requests to the local Development runtime returned healthy `/health/live` and `/health/ready`. Its published catalogue returned one seeded item, Sample Cloud Foundation 1.0.0, with SHA-256 `408ccf82de5fd113aa6aa9f17fa167abcf5e57284017931a39da2c93021eed11`. The archive has five documentation members and passes ZIP CRC validation. Catalogue query checks for product name, category, USD price sort, and no-result search returned the expected single/zero results.

This is local Development evidence only. It does not establish a production URL, production database, production identity, logs, TLS, external health, or safe public artifact delivery. The product detail marks license, compatibility and release notes unavailable; Development checkout is simulated and the account control remained in its session-checking state during inspection.

An initially observed API process was stale and returned 404 for routes present in source. A fresh current-source API process was then built against disposable PostgreSQL: all 83 API integration tests passed; `/health/live` returned 200 and signed-out owner/reviewer endpoints returned 401 with security headers. This does not verify production hosting.

## Production prerequisites not met

- Owner decision naming the host, project, region, spend boundary, production URL and deployment owner.
- Production identity provider/OIDC and tested role provisioning; secure JWT signing secret; configured independent reviewer/publisher identities.
- Managed PostgreSQL, reviewed migration/rollback plan, backup/restore drill, retention and recovery ownership.
- Durable private artifact object storage, access policy and lifecycle controls; no local filesystem storage in production.
- TLS ingress, trusted proxy/network configuration, origin policy, production rate limits, WAF/abuse protection and secret-store integration.
- ClamAV clean results exist for the seven current exact package versions; scan changed artifacts again before review. A managed production scanner service, complete runtime dependency SBOM closure and reviewer decisions remain outstanding.
- Full npm audit completed with zero vulnerabilities across production and development dependencies. Container image scanning remains outstanding.
- Operational logs, monitoring/alerting, incident response, deployment rollback, migration recovery, and external smoke/health checks.
- Full API, browser, mobile/responsive and authorized-admin workflows verified against the current release candidate.

## Actions taken

No deployment, resource provisioning, database migration, candidate registration, publication, commit or push occurred. No `gcloud`, `aws`, Terraform or Docker CLI/provider credentials are available locally. Neon Free evaluation is authorized, but no Neon project is configured, its use from Cloud Run may incur unapproved GCP egress, and the API still needs a tested private object-storage adapter before a cloud target can be implemented. The provider free-tier analysis is in [DEPLOYMENT.md](DEPLOYMENT.md).


## AWS direction supersedes prior free-tier analysis — 2026-11-26

Historical AWS cost note: the former $24.53 estimate omitted Amplify SSR and multi-AZ Secrets Manager endpoints. The latest owner instruction accepts the corrected estimates, uses small-launch ($59.19/month including GST planning), and sets $129.26 as the high-usage planning reference. The current blocker is external AWS setup plus technical release gaps, not the former $25 cap. No resource, account upgrade, apply, or deployment occurred.
