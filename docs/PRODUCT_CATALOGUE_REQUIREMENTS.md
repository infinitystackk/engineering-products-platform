# Mandatory Deliverable — Complete Engineering Products Catalogue

Status: Mandatory acceptance specification
Applies to: All engineering product development, integration, release and production-readiness work.
Relationship: Supplements `docs/PROJECT_SPECIFICATION.md`; it does not replace existing architecture, security or branch-safety requirements.

## Acceptance principle

The platform is not complete when only the marketplace, User Portal, Admin Portal or shared platform foundation is implemented. All 14 product areas below must become meaningful, independently usable products with dedicated UI, APIs, domain logic, persistent data, workflows, integrations, documentation and tests, reusing shared platform services.

A catalogue listing, static UI, mock API, demo-only action or generated configuration file alone is not a completed product. Clearly label simulations and sample data; never represent them as live provider operations.

## A. Mandatory product portfolio

### 1. Infrastructure and Cloud Engineering
- Multi-cloud IaC for AWS, Azure and GCP.
- Module/template catalogue; network, compute, storage, database and Kubernetes provisioning.
- Environment and isolated state management.
- Validation, planning, policy checks and approval-controlled execution.
- Inventory, drift detection, cost estimation and lifecycle management.
- Deployment, upgrades, rollback and safe destruction.

### 2. DevOps Automation
- CI/CD pipeline creation and management.
- GitHub Actions and Azure DevOps integration.
- Build, test, package and security scanning.
- Artifact and release management.
- Environment promotion, deployment approvals and strategies.
- Execution history, rollback, reusable templates and notifications.

### 3. Kubernetes Management
- AKS, EKS, GKE and local Kubernetes.
- Cluster registration/inventory; workload, namespace and configuration management.
- RBAC, policies, autoscaling and resource management.
- Cluster health, upgrades, backups and recovery.
- Deployment, monitoring and troubleshooting workflows.

### 4. Helm Management
- Chart creation/management, validation, testing and dependencies.
- Versioning, packaging, OCI publishing and repository management.
- Values configuration and environment-specific deployments.
- Install, upgrade, release history and rollback.

### 5. GitOps Delivery
- Argo CD integration and Git repository connections.
- Application and ApplicationSet management.
- Multi-environment and multi-cluster delivery.
- Synchronization, reconciliation and drift detection.
- Deployment health, promotion, rollback, audit and access control.

### 6. Monitoring and Observability
- Prometheus, Grafana, Loki, Tempo and OpenTelemetry integration.
- Metrics, logs, distributed traces and service discovery.
- Dashboards, alert management, SLO/SLA and service health reporting.
- Incident management, notification and escalation.
- Retention, tenant dashboards and platform self-monitoring.

### 7. Security and DevSecOps
- SAST, DAST, software composition, secret, container, infrastructure and Kubernetes scanning.
- SBOM generation, artifact signing and provenance.
- Vulnerability management and remediation.
- Policy-as-code and compliance reporting.
- CI/CD and Product Factory integration.

### 8. Product Factory
- Reusable product templates and manifests.
- Secure source/package ingestion and isolated build execution/job queues.
- Artifact validation and quarantine.
- Malware, secret, dependency and license scanning.
- SBOM and provenance generation.
- Approval-controlled publishing and immutable versioned artifacts.

### 9. Platform Engineering
- Internal developer portal and engineering service catalogue.
- Ownership and lifecycle management.
- Golden paths and project scaffolding.
- Self-service environments and infrastructure.
- Deployment/documentation automation.
- Engineering scorecards and developer productivity telemetry.

### 10. FinOps and Cloud Cost Management
- AWS, Azure and GCP billing integrations.
- Cost allocation/tagging, budgets, forecasts and alerts.
- Utilization and idle-resource detection; rightsizing recommendations.
- Cost anomaly detection, dashboards and reporting.
- Explicitly distinguish sample billing data from actual provider billing data.

### 11. DBOps and Data Operations
DBOps:
- Database provisioning/lifecycle; PostgreSQL and extensible adapters.
- Schema/migration management; backup, restore, replication and HA.
- Monitoring, performance, capacity, security and access management.
- Disaster recovery, upgrades and rollback.

DataOps (a real product capability, not a renamed DBA dashboard):
- Data source/connection management.
- Data ingestion and scheduled pipelines; batch and incremental processing.
- Data validation/quality rules, transformation and orchestration.
- Dataset/pipeline versioning, lineage and execution history.
- Failure handling, retries, alerts, access control, audit and operational dashboards.

### 12. MLOps
- Dataset ingestion/validation, preprocessing and feature management.
- Experiment tracking; model training, tuning and evaluation.
- Model registry/versioning, packaging and deployment.
- Inference management, model/data drift detection and retraining workflows.
- Audit history.

### 13. LLMOps
- Multi-provider model gateway/configuration.
- Prompt creation, versioning, evaluation and regression/quality tests.
- RAG pipelines, vector database integration and document retrieval evaluation.
- Guardrails and model security.
- Token, latency and cost tracking; rate limits, fallback and provider management.
- Secure deployment and autoscaling.

### 14. AIOps
- Telemetry/event ingestion, normalization, deduplication and correlation.
- Anomaly detection/classification and root-cause analysis.
- Remediation recommendations and approval-controlled automated remediation.
- Model training, evaluation and lifecycle.
- Incident history, audit and observability.
- Integrations with Monitoring, DevOps, Kubernetes and Security.

## B. Per-product completion requirements

Each product must have:
1. Dedicated product identity, catalogue listing and description.
2. Functional user interface.
3. Working APIs and domain/business logic.
4. Persistent data models and database migrations.
5. Product-specific workflows and lifecycle management.
6. Background jobs/worker integration where needed.
7. Shared identity, RBAC, tenant isolation and project context.
8. Integration and secrets management.
9. Audit logging, notifications and observability.
10. Product-specific automated tests.
11. Reproducible local demonstration.
12. Docker/deployment configuration and operational documentation.
13. Error handling, recovery, upgrades and rollback.
14. Marketplace packaging, versioning and publishing.
15. Usage, entitlement and licensing controls where commercially applicable.

## C. Marketplace integration

Every product must be discoverable and manageable through the marketplace. Support categories/subcategories, descriptions/capabilities/features, versions/release notes, screenshots/docs/specifications, pricing/licensing, trials/demo access, vendor ownership/publishing permissions, moderation, search/filtering, secure downloads/entitlement checks, updates/version lifecycle, purchases/subscriptions/orders.

Admins must manage the catalogue without direct database edits.

## D. Cross-product integration

Implement documented, versioned APIs/events and actual workflows:
- DevOps invokes Security scans and deploys through Kubernetes/GitOps.
- Infrastructure provisions environments used by Kubernetes, DBOps and Platform Engineering.
- Helm charts are consumed by Kubernetes and GitOps.
- Monitoring feeds AIOps correlation and incident analysis.
- AIOps recommendations can request approval-controlled DevOps/Infrastructure remediation.
- DataOps supplies validated datasets to MLOps.
- MLOps and LLMOps share appropriate model evaluation/deployment/observability services.
- FinOps receives infrastructure and cloud usage data.
- Product Factory uses DevOps, Security, artifact storage and publishing approvals.
- Shared notifications, audit, secrets, identity and tenant context are reused.

Avoid circular dependencies and duplicated shared services.

## E. Completion matrix and states

Maintain `docs/PRODUCT_CATALOGUE_COMPLETION_MATRIX.md`. Track each product's backend, frontend, data/migrations, integrations, security, automated tests, local demo, deployment, documentation, marketplace publishing, blockers and evidence.

Allowed states:
- Not started
- Existing implementation audited
- In progress
- Implemented
- Tested
- Integrated
- Demo verified
- Production readiness assessed

A product cannot be marked complete based on catalogue presence alone. State transitions require evidence and must not imply more verification than was performed.

## F. Final acceptance

All 14 products must have meaningful, independently usable, tested and demonstrable functionality. Each needs at least one reproducible end-to-end workflow, appropriate permissions and tenant isolation, operational audit/telemetry, shared-platform integration, marketplace/admin manageability and documented deployment/operations. Production readiness is assessed separately and only after evidence-backed security, reliability and operational checks.

Prioritize actual product functionality and integration before cosmetic enhancements or unnecessary platform features.
