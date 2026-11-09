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
- `transformations`: zero or one read-only SQL SELECT/WITH query (10,000 characters maximum)
- `qualityRules`: up to 100 typed rules (`not-null`, `unique`, `accepted-values`, `range`, `freshness`, `row-count`)

## Deployment target API

- `POST /api/dataops/deployment-targets` — create a deployment target.
- `GET /api/dataops/deployment-targets?projectId={guid}` — list active targets in a tenant-owned project.

A target request contains project/environment IDs, cloud provider, CI provider, exact OIDC issuer, subject and audience. The service derives the state backend and a collision-resistant state key. OIDC trust must still be configured in the cloud account by its owner. This registry does not exchange tokens, provision state storage, create IAM roles, run Terraform, or deploy workloads.

## Pipeline run lifecycle and first execution adapter

- Pipeline runs are persisted with tenant/project/pipeline/environment identity, idempotency key, attempts, row counts, quality results and lifecycle timestamps.
- Tenant admins can queue, list, inspect, cancel and retry runs through the DataOps API.
- A separate hardened DataOps worker claims queued runs using PostgreSQL row locks with SKIP LOCKED, recovers interrupted runs, retries transient connector failures up to three attempts and checks cancellation.
- The first real execution adapter moves rows between PostgreSQL-compatible endpoints (self-managed PostgreSQL, Azure Database for PostgreSQL, Amazon RDS for PostgreSQL and Cloud SQL for PostgreSQL). The connector secret value is an Npgsql connection string; set DataOps:AllowedDatabaseHosts to the exact hosts or approved domain suffixes the worker may reach.
- Connector secret values are decrypted only inside the worker. They must contain PostgreSQL connection strings, and the destination table must already exist with compatible columns.
- SQL transformations are read-only SELECT/WITH queries. Data is written in a destination transaction; supported quality rules run before commit. A quality failure rolls back the destination write.
- Connector egress is fail-closed against DataOps:AllowedDatabaseHosts. Production connectors must use TLS with certificate and hostname verification (`SSL Mode=VerifyFull`). The Compose development worker defaults to the local db host.
- Production environment runs remain blocked until shared approval workflow integration is complete.

The first worker intentionally does not claim support for SQL Server, Redshift, BigQuery, Python, dbt, joins/filters/aggregations, streaming or scheduled runs. Definitions using those connectors/steps are rejected by the worker rather than reported as successful.

## Remaining work before DataOps is complete

- Provider-native connectors for Azure Data Factory/SQL, AWS Glue/Redshift and GCP BigQuery/Dataflow, plus SQL Server, Python and dbt adapters.
- Scheduler, task-level DAG execution, streaming and bounded parallelism.
- Data contracts, schema evolution, lineage and catalogue.
- Provider-specific infrastructure modules and state bootstrap/locking/recovery.
- Generated and executed GitHub Actions/Azure DevOps templates using cloud-owner-configured OIDC trust.
- Shared approval integration and controlled deploy/rollback lifecycle.
- Prometheus metrics, Grafana dashboards, actionable alerts and runbooks.
- Automated integration, security, load, disaster-recovery and end-to-end tests.

No pipeline data is currently read or moved and no cloud resources are provisioned by these APIs.
