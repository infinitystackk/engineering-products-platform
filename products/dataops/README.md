# DataOps

Status: **Foundation in progress**. This product is not production-ready and does not yet execute data workloads or provision cloud resources.

## Implemented vertical slice

- Tenant-admin protected API under `/api/dataops`.
- Pipeline version records scoped to a tenant and an existing platform project.
- Immutable versions keyed by tenant, project, slug and version.
- JSONB definition storage with SHA-256 definition fingerprint.
- Initial schema supports batch pipelines across Azure, AWS and GCP.
- Definition validation for source and destination connector references, transformation steps and quality rule types.
- Inline credentials are rejected. Source and destination secret references must resolve to the current tenant's encrypted platform secret vault.
- Creation is audited through the shared platform audit stream.
- API-backed Next.js workspace can create a DataOps project, manage tenant secret references, validate a pipeline definition, save immutable versions and browse the latest version per pipeline.

## API contract

- `POST /api/dataops/pipelines/validate` — validate a definition without persisting it.
- `POST /api/dataops/pipelines` — create an immutable pipeline version.
- `GET /api/dataops/pipelines?projectId={guid}` — list versions in a tenant-owned project.
- `GET /api/dataops/pipelines/{pipelineVersionId}` — retrieve metadata and the JSON definition.

Definition schema v1:

- `schemaVersion`: `1.0`
- `provider`: `azure`, `aws`, or `gcp`
- `pipelineType`: `batch` (streaming is not yet supported)
- `source` and `destination`: connector, dataset and tenant secret reference
- `transformations`: up to 50 typed steps (`sql`, `dbt`, `python`, `filter`, `join`, `aggregate`)
- `qualityRules`: up to 100 typed rules (`not-null`, `unique`, `accepted-values`, `range`, `freshness`, `row-count`)

## Not implemented yet

- Connector execution engine and real source/destination adapters.
- Durable pipeline run/task state, scheduler, retries, idempotency and cancellation.
- Data contract registry, schema compatibility and executable quality-rule engine.
- Artifact packaging, provenance and environment promotion.
- Azure/AWS/GCP deployment modules and isolated remote state integration.
- GitHub Actions and Azure DevOps reusable deployment templates.
- OIDC federation for each cloud and CI provider.
- Prometheus instrumentation, Grafana dashboards and alert rules.
- Lineage/catalogue, governance, SLOs and operational runbooks.

No connector data is read, no SQL/Python/dbt is executed, no pipeline is scheduled, and no cloud resources are created by the current vertical slice. These boundaries are intentional until provider adapters, approval gates and isolated execution workers are implemented and validated.
