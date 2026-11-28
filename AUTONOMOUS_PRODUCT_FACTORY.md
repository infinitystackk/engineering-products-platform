# Autonomous Product Factory

## Current implementation

The current Product Factory is a **local, human-operated workflow slice**, not an autonomous AI organization. It persists research evidence, confidence and opportunity state per tenant; records deterministic validation/scoring/solution proposal executions; and builds one fixed repository-owned product template into a private draft package. The dashboard displays database-backed runs and drafts.

Research uses the public GitHub Issues Search API without authentication. Search results are untrusted leads, grouped by exact normalized title and category. Three independent repositories are needed for High confidence. This threshold is a conservative local rule, not a statistical frequency estimate or proof of market demand. The provider reports AI as unconfigured and all rule-based runs report zero tokens/cost.

## Lifecycle available today

1. Tenant administrator submits a bounded GitHub issue query.
2. The API stores evidence URL, repository, title, summary, dates and a tenant-scoped problem record.
3. A deterministic validator assigns Low/Medium/High confidence from independent repository count.
4. A signed-in operator enters all eight weighted scores and rationales.
5. A person authors and persists a solution proposal.
6. The API copies the reviewed `issue-triage-cli` template into a temporary tenant workspace, runs its fixed unit test command with a cleared environment and 30-second timeout, creates a versioned ZIP, checks the Product Manifest and archive, computes SHA-256, and persists a private `$5.00 USD` Draft.

Research-source text, customer uploads, generated code and dependencies are not executed. The builder is allowlisted to this repository-owned template. The process is not an OS/container sandbox; do not use it for arbitrary source. Draft artifacts are stored in a local private directory and are served only to the owning tenant administrator. A tenant administrator may submit a draft to a private `PendingApproval` state after tests, manifest, checksum and archive are reverified; the transition is audited. There is no approve/reject decision, catalogue record or publish action.

## Not implemented

AI provider abstraction/configuration, nine independently orchestrated AI agents, daily scheduler/worker, alternative-product research, automated solution-gap analysis, generated implementation code, arbitrary product repositories, OS-level sandboxing, security/dependency scans, SBOM/provenance, approval decisions, publication, commerce, customer downloads, production deployment and monitoring alerts. The dashboard labels provider and schedule status honestly.

## Local configuration

Configure the existing `ConnectionStrings__Postgres` and Development signing-key settings through environment variables. Optional `ProductFactory__ArtifactsPath` selects the private local artifact directory. Do not put secrets in tracked appsettings files. `PRODUCT_FACTORY_SCHEDULED_RESEARCH=true` currently changes a displayed configuration flag only; it does not start a worker.

Run the API from its project directory so it can locate the repository template, and run the Next.js app with `PLATFORM_API_URL` pointing at the API. Sign in as a Development tenant administrator at `/account`, then open `/console/product-factory`.

