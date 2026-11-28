# Post-Launch Roadmap

Product development stays frozen until a production launch has been verified and the service is stable. These are ordered release gates, not claims that work is complete.

## Before any launch

1. Choose and configure a hosting project, URL, budget boundary, deployment owner and protected release workflow.
2. Establish production OIDC, roles, reviewer/publisher allowlists, managed database, encrypted object storage and secret management.
3. Maintain an approved scanner configuration. Re-scan every exact intended package version at release and record fresh evidence in the versioned acceptance report. The seven current delivery candidates have local ClamAV clean evidence; any changed artifact requires a new scan. Preserve the existing rule that unscanned or detected packages cannot be approved or published.
4. Rebuild the runtime from the exact checkout. Run the full API/PostgreSQL/migration, package, frontend and browser suites. Confirm the owner/reviewer API routes match the deployed image.
5. Add database and artifact backup/restore drills, migration recovery, telemetry/alerts, incident response, deployment rollback and external health checks.
6. Approve release metadata, licenses, compatibility and release notes for each eligible package. Make separate reviewer and publisher decisions. Verify entitlement/download hashes end to end.
7. Deploy through the configured protected workflow; test public discovery, identity, role-denied/allowed operations, downloads, logs, health and rollback. Record the public URL and exact release digest only after external checks succeed.

## After launch stability is demonstrated

Resume one product at a time, beginning with the highest-priority problem supported by customer evidence. For each product, require an executable implementation, accurate boundaries, configuration/security, meaningful tests, independent package, SPDX/SHA-256, extracted-package verification, malware scan, Product Factory review/approval, authenticated download test and operational documentation. Publish only after the same release gates pass.

AI & Data remains one product across AIOps, MLOps, LLMOps and DataOps. Multi-Cloud Infrastructure remains provider-specific source modules until it has a tested, secured, independently packaged delivery. Do not use portfolio cards as evidence of product completion.

## Marketplace launch blocker execution — 2026-11-26

Current local release checks have been completed and documented in [LAUNCH_READINESS_REPORT.md](LAUNCH_READINESS_REPORT.md). The marketplace remains blocked until the production technical controls are implemented and verified: production OIDC and role provisioning, durable private object storage, migration/recovery automation, verified backup/restore, monitoring/incident response, a protected deployment workflow, and external health/access/rollback verification. An Azure Container Apps architecture is recommended in [DEPLOYMENT.md](DEPLOYMENT.md), but is not yet implemented or deployed. No paid resources, candidate registrations, approvals, publications or pushes occurred.
