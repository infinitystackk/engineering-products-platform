# DataOps

Status: **Foundation in progress**. The repository now includes versioned pipeline definitions and a tenant-scoped deployment-target registry. It is not yet a complete or production-ready data platform.

## Implemented API-backed foundation

- Tenant-admin protected pipeline API under `/api/dataops/pipelines`.
- Immutable pipeline versions scoped to tenant and project, with JSONB definitions and SHA-256 fingerprints.
- Batch definition validation for Azure, AWS and GCP; inline credentials rejected.
- Source/destination secret references must resolve to the tenant's encrypted platform vault.
- Shared audit events for pipeline version creation.
- Tenant-scoped deployment target registry under `/api/dataops/deployment-targets`.
- Deployment targets bind an active project environment to Azure/AWS/GCP and GitHub Actions/Azure DevOps.
- Exact OIDC issuer/subject/audience metadata is validated; wildcard subjects are rejected and cloud credentials are never stored.
- Remote-state backend selection is provider-specific (S3, Azure Blob, GCS). State keys are generated server-side and scoped by tenant/project/provider/environment.
- Production environments are marked as requiring approval. This registry does not perform deployments or bypass the shared approval workflow.

## Pipeline definition schema v1

- `schemaVersion`: `1.0`
- `provider`: `azure`, `aws`, or `gcp`
- `pipelineType`: `batch`
- `source` and `destination`: connector, dataset and tenant secret reference
- `transformations`: up to 50 typed steps (`sql`, `dbt`, `python`, `filter`, `join`, `aggregate`)
- `qualityRules`: up to 100 typed rules (`not-null`, `unique`, `accepted-values`, `range`, `freshness`, `row-count`)

## Deployment target API

- `POST /api/dataops/deployment-targets` — create a deployment target.
- `GET /api/dataops/deployment-targets?projectId={guid}` — list active targets in a tenant-owned project.

A target request contains project/environment IDs, cloud provider, CI provider, exact OIDC issuer, subject and audience. The service derives the state backend and a collision-resistant state key. OIDC trust must still be configured in the cloud account by its owner. This registry does not exchange tokens, provision state storage, create IAM roles, run Terraform, or deploy workloads.

## Remaining work before DataOps is complete

- Real source/destination connector adapters and an isolated durable execution worker.
- Durable run/task history, scheduler, retry policy, cancellation and idempotency.
- Executable transformation and data-quality engines; contracts, lineage and catalogue.
- Provider-specific infrastructure modules and state bootstrap/locking/recovery.
- Generated and executed GitHub Actions/Azure DevOps templates using cloud-owner-configured OIDC trust.
- Shared approval integration and controlled deploy/rollback lifecycle.
- Prometheus metrics, Grafana dashboards, actionable alerts and runbooks.
- Automated integration, security, load, disaster-recovery and end-to-end tests.

No pipeline data is currently read or moved and no cloud resources are provisioned by these APIs.
