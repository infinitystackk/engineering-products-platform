# DataOps Product Blueprint

Status: approved scope for the next product implementation after Infrastructure acceptance.
Architecture: modular monolith with isolated background workers; reuse the platform's shared identity, tenant, secrets, integrations, workflow, approval, job, notification, artifact, audit and telemetry capabilities.

## Product outcome

Deliver an independently usable DataOps product that lets a tenant define, validate, deploy, operate and observe data pipelines across Azure, AWS and Google Cloud. The same versioned pipeline and environment model must work across local development, development, QA/test, UAT, staging and production without copying pipeline logic or sharing mutable production state.

This is a real operational product, not a static dashboard or a mock pipeline runner. Any connector or execution mode that is not wired to a real provider must be explicitly labelled as a simulation.

## Product capabilities

1. **Data platform foundation**
   - Provider-neutral data platform project, workspace, dataset, pipeline and deployment-target contracts.
   - Provider adapters for cloud-native storage, orchestration, processing, catalog and warehouse services. Preserve provider-specific features rather than flattening them into false equivalence.
   - Versioned reusable Terraform modules and deployment components, pinned to reviewed source revisions.
   - Reusable network, private connectivity, identity, secrets, storage, compute/orchestration, catalog, warehouse and observability building blocks.
   - Configuration overlays per environment; no credentials or environment-specific secrets in source control.

2. **Pipeline lifecycle**
   - Create and version ETL/ELT pipeline definitions with source, transformation, destination, schedule, parameters, dependencies and retry policy.
   - Support batch first, then event/streaming execution as a separate capability.
   - Validate pipeline schemas, connector compatibility, required parameters, data contracts and environment policy before deployment.
   - Build immutable pipeline artifacts with checksums and provenance; promote the same artifact between environments.
   - Run history with state transitions, logs, retries, cancellation, duration, row/byte counts and error details.
   - Idempotent execution keys, bounded concurrency and durable worker leases before enabling production scheduling.

3. **Data quality and governance**
   - Versioned data contracts and schema compatibility checks.
   - Reusable quality rules: nullability, uniqueness, referential integrity, accepted ranges, freshness, volume anomalies and custom SQL assertions.
   - Persist quality results with dataset/pipeline/run/environment identity.
   - Dataset inventory, ownership, classification, retention metadata and lineage between source, transformation and destination.
   - Quality failure policy: fail, quarantine or continue only when explicitly configured and approved.
   - Audit configuration changes, promotions, manual reruns, policy decisions and access to sensitive data.

4. **Multi-cloud and multi-environment delivery**
   - Azure, AWS and GCP deployment adapters behind stable application contracts.
   - Explicit capability matrix per provider/service; unsupported combinations fail validation rather than silently falling back.
   - Environment promotion path: local -> dev -> QA/test -> UAT/staging -> production, with immutable artifacts and environment-specific approvals.
   - Isolated remote IaC state per tenant/project/provider/environment; encryption, locking, versioning, least-privilege access and documented recovery.
   - Reusable Terraform modules with typed inputs/outputs, provider/version constraints, examples, tests and provenance.
   - Bootstrap state backends separately from workload deployment. Never store state or credentials in downloadable ZIPs.

5. **CI/CD integrations**
   - First-class reusable GitHub Actions workflows and Azure DevOps YAML templates for validate, test, package, scan, publish, deploy, smoke-test and promote.
   - Shared pipeline contract with provider-specific deployment jobs; parity of security and approval controls between the two CI/CD systems.
   - OIDC/workload identity federation for short-lived cloud credentials; no long-lived access keys in pipeline variables or repository secrets.
   - Minimum token/job permissions, protected environments, required reviewers, separation of duties, concurrency groups, deployment locks and immutable artifact handoff.
   - Pin external GitHub Actions to reviewed commit SHAs; pin task/tool versions in Azure DevOps.
   - SAST, dependency, secret, container and IaC scanning; data contract and quality tests; SBOM/provenance where supported.
   - Rollback/roll-forward strategy and post-deployment smoke checks. A pipeline deployment must not imply that the data job has succeeded.

6. **Monitoring and operations**
   - Prometheus metrics and Grafana dashboards for API, worker, scheduler, connector, pipeline, data-quality and deployment health.
   - Metrics: pipeline run count/success/failure, queue depth/age, duration, retries, throughput, freshness lag, records processed/rejected, quality-rule failures, connector latency, deployment outcomes and worker saturation.
   - Structured logs with correlation IDs, tenant/project/pipeline/run/environment labels; redact credentials and sensitive payloads.
   - Alert rules for freshness/SLA breaches, repeated failures, queue backlog, connector outages, quality regressions and deployment failures.
   - SLI/SLO views and alert routing through the shared notification subsystem.
   - Do not put secrets, row-level data, PII or unrestricted high-cardinality identifiers into Prometheus labels.

## Reference architecture

```text
Next.js DataOps workspace
        |
        v
ASP.NET Core DataOps API
        |
        +--> DataOps domain + PostgreSQL (definitions, versions, runs, quality, lineage)
        |
        +--> Shared platform: identity/tenant/RBAC, secret vault, integrations,
        |    workflow/approvals, durable jobs, notifications, artifacts, audit
        |
        +--> Provider adapters: Azure | AWS | GCP
        |
        v
Isolated DataOps workers / scheduler
        |
        +--> Pipeline validation and packaging
        +--> CI/CD hand-off (GitHub Actions | Azure DevOps)
        +--> OIDC federated deployment
        +--> Data runtime / connector execution
        |
        v
Prometheus metrics --> Grafana dashboards and alert rules
```

Transport depends on application contracts; application logic depends on domain abstractions; cloud SDKs, PostgreSQL and CI/CD provider APIs remain infrastructure adapters. Keep the modular monolith until measured scaling or isolation needs justify extraction.

## Initial domain model

- DataOpsProject, DataPlatformTarget, DataEnvironment and ProviderCapability.
- Dataset, DatasetVersion, DataContract and DataLineageEdge.
- PipelineDefinition, PipelineVersion, PipelineArtifact and PipelineDeployment.
- ConnectorDefinition, ConnectorBinding and SecretReference (never secret material).
- PipelineRun, PipelineTaskRun, Schedule, RetryPolicy and RunEvent.
- QualityRule, QualitySuite, QualityEvaluation and QualityFinding.
- DeploymentApproval, PromotionRecord, AuditEvent and ObservabilityBinding.

All tenant-owned records must carry tenant scope and be protected by API-level authorization and query filters. Definitions are versioned and immutable once released; environment-specific configuration is a separately versioned binding.

## Delivery sequence

### Phase 0 — shared foundation and infrastructure acceptance
- Complete Infrastructure free/paid download flow, verified export validation and CI.
- Confirm reusable multi-cloud module contracts, isolated state, environment layout, OIDC patterns and monitoring bootstrap are suitable for DataOps.
- Reuse existing shared platform primitives; do not duplicate identity, vault, approvals, workflow, audit or artifact services.

### Phase 1 — DataOps vertical slice
- Add DataOps domain, DTOs, API endpoints, EF Core persistence/migration and tenant isolation.
- Create one real, locally runnable batch pipeline adapter and deterministic test fixture.
- Implement pipeline versioning, validation, immutable packaging, run records and quality checks.
- Build product-specific UI for projects, datasets, pipelines, environments, runs and quality results.
- Provide end-to-end local demo with reproducible test data; label unsupported cloud actions clearly.

### Phase 2 — multi-cloud infrastructure and deployment
- Implement Azure/AWS/GCP provider capability adapters and reusable modules.
- Provision/validate environment foundations only through explicit user-authorized workflow steps.
- Add remote state bootstrap, state isolation/locking, OIDC federation and environment promotion.
- Generate and validate both GitHub Actions and Azure DevOps pipelines; exercise them with non-production identities.

### Phase 3 — observability and governance
- Instrument API, workers and pipeline lifecycle with Prometheus metrics.
- Ship Grafana dashboards, alert rules, run correlation, SLOs and notification routing.
- Add lineage, catalog metadata, data contracts, quality policies and audit reporting.

### Phase 4 — production hardening
- Durable distributed queue/leases, scheduler recovery, idempotency, retries and cancellation.
- Tenant-isolation and authorization threat tests; secret/PII redaction; policy and approval tests.
- Performance/load tests, disaster-recovery drills, backup/restore evidence, supply-chain scans and operator runbooks.
- Enable production deployments only after owner-provided OIDC identities, protected environments, monitoring and explicit approval.

## Acceptance criteria

- A tenant can create a project, connect an approved source and destination, define and version a pipeline, validate it, package it and run a complete end-to-end batch demo.
- A pipeline can be promoted across at least dev, QA/staging and production with distinct configuration and isolated state; production requires approval.
- Azure, AWS and GCP have provider-specific capability tests and reusable modules; unsupported services are rejected explicitly.
- Both GitHub Actions and Azure DevOps templates build/test/package and deploy through OIDC without long-lived cloud credentials.
- Pipeline runs, retries, failures, data quality, freshness and deployment outcomes persist and are visible in the UI.
- Prometheus metrics, Grafana dashboards and actionable alerts are included and validated from a reproducible demo.
- Tenant isolation, RBAC, audit, secret redaction, idempotency and failure recovery have automated tests.
- CI passes on the exact release commit; Docker demo, API tests, migration checks, frontend typecheck/build and end-to-end tests are evidenced.
- Documentation includes architecture, provider capability matrix, environment/state model, OIDC setup, pipeline templates, operations, monitoring, rollback and safe teardown.
- No live cloud resources are provisioned and no production deployment occurs without explicit owner authorization.

## Relationship to MLOps and AIOps

Use the same product engineering pattern rather than copying DataOps implementation:
- Shared platform services and provider adapters remain common.
- MLOps owns datasets/features, experiment tracking, model registry/versioning, training/evaluation, model deployment, model monitoring and drift.
- AIOps consumes telemetry/events, correlates incidents, detects anomalies, classifies incidents, recommends root causes and offers policy/approval-controlled remediation.
- Both products receive their own domain model, persistence, API, worker workflows, UI, integrations, observability, security tests and reproducible end-to-end demo.
- Cross-product flows use versioned APIs/events. DataOps datasets may feed MLOps training; Monitoring telemetry may feed AIOps incident analysis. Neither product should be represented as complete by a dashboard-only integration.
