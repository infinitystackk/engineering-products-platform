# Governing Project Specification — Engineering Products Platform

Last reviewed: 2026-11-06. This is the single source of truth for ongoing delivery.

## Product vision
Deliver one integrated modular Engineering Products Platform combining (1) a marketplace for versioned engineering products, (2) a secure Product Factory, and (3) reusable engineering capabilities for cloud, infrastructure, DevOps, AI/ML, databases, GitOps and observability. Preserve sound existing decisions; do not rebuild completed work.

## Marketplace
- Storefront/catalogue: responsive product discovery, categories, search, filters, product details, compatibility, licensing, release notes, versions and integrity evidence.
- Product Registry owns canonical identity and immutable versioned releases. Catalogue owns listing metadata and references product IDs without cross-module persistence ownership.
- Product Factory: versioned declarative templates, validated parameters, allowlisted tools, isolated ephemeral workers, resource/time limits, no production credentials, package inspection, tests/scans, SHA-256, SBOM and provenance.
- Private quarantine and human-approved publishing. Never treat a manifest alone as proof of package safety.
- Customer accounts, organizations, purchase history, invoices, support, orders and entitlements.
- Payment-provider abstraction and sandbox checkout first. Verify signed webhooks, enforce idempotency and reconcile asynchronous state. Live payments require explicit owner approval.
- Secure downloads require server-side entitlement checks, short-lived signed URLs, rate limits, expiry/revocation and audit events. Never expose permanent public artifact URLs.

## Engineering products
Each module needs a product-specific dashboard, APIs/contracts, configuration, workflows, audit history, observability, tests and documentation. Reuse shared platform services.
- MLOps: datasets, experiments, model registry/versioning, training/evaluation/deployment, drift and monitoring.
- AIOps: event/log correlation, anomaly detection, incident classification, root-cause recommendations, alert noise reduction and policy-controlled remediation.
- DBOps: inventory, provisioning, migrations, backup/recovery, performance, patching, HA and DR.
- LLMOps: providers/models, routing, prompts/versioning, RAG, evaluation, guardrails, token/cost tracking and observability.
- DevOps: source integrations, build/test/release, artifacts, approvals, promotion and rollback.
- ArgoCD/GitOps: app registration, sync/drift/health/history, clusters and rollback.
- Helm: repositories/charts, values, validation, release upgrade/rollback and tests.
- Monitoring: metrics, logs, traces, dashboards, alerts, SLI/SLO, service health and capacity.
- IaC/Cloud: reusable modules, plan/apply, isolated state, drift, policy, cost and lifecycle.

## Shared architecture
Start with a modular monolith and separately isolated background workers. Extract services only with evidence. Shared capabilities include identity, OIDC/SSO, OAuth2, tenants/orgs/projects, RBAC, API authorization, Product Registry, Catalogue, Orders, Payments, Entitlements, Downloads, Administration, cloud adapters, workflow orchestration, scheduling, secrets/configuration, notifications, audit, policy and telemetry.
Maintain dependency direction: transport -> application -> domain; infrastructure implements interfaces. Domain code must not depend on ASP.NET Core, EF Core or cloud SDKs.

## Multi-cloud and environments
Support Azure, AWS and GCP through provider-specific adapters behind common capabilities. Use appropriate native services for compute, network, Kubernetes, object storage, identity, secrets, databases, registries and monitoring; do not force false equivalence.
Support local, development, QA, UAT, staging and production with environment-specific configuration, isolated state, least privilege, promotion gates, approvals, health checks and rollback. No hardcoded environment values or credentials.
Use Terraform/OpenTofu, Azure Bicep and CloudFormation as appropriate. Version and validate modules; protect state and destructive actions.

## CI/CD and automation
Provide equivalent secure Azure DevOps and GitHub Actions patterns: reusable templates/workflows/composite actions; build, tests, quality, SAST, dependency/secret/container/IaC scans; SBOM/provenance; OIDC, minimum permissions, short-lived credentials; protected environments, approvals, concurrency, immutable artifacts, smoke tests and rollback. Pin third-party actions to reviewed immutable SHAs.
PowerShell modules use advanced functions, validated parameters, structured logs, safe errors, idempotency, Pester tests and secure secret handling.

## Security and UX
Deny by default; enforce authorization in APIs/services, isolate tenants, encrypt data, use secret stores, audit sensitive actions, validate inputs, rate-limit sensitive endpoints and treat product source/templates/archives as untrusted. Infrastructure remediation requires policy and approval.
Build a premium AI-native responsive interface with reusable design tokens/components, polished typography, dark/light themes, navigation/search/command patterns, dashboards, activity, visualizations, workflow graphics and product-specific views. Use tasteful animation, accessibility, keyboard navigation and reduced-motion support.

## Demo and completion
Demo scenarios: catalogue/product detail; approved-template Product Factory build; customer sandbox checkout and entitlement; short-lived authorized download; IaC plan; CI/CD and environment promotion; Helm/ArgoCD workflow; monitoring/AIOps incident; MLOps/LLMOps workflows; disposable DBOps workflow; OIDC/RBAC/audit. Simulations must be clearly labelled and never represented as real cloud/payment/model/deployment actions.
Demo-ready means clean documented startup, integrated storefront/API/database, working marketplace and Product Factory core flows, each product has a functional workflow or labelled simulation, security/audit is demonstrable, CI is green, tests pass and limitations are documented. Production readiness is a separate bar.

## Branch and safety policy
main is stable; develop is integration; feature branches are temporary. Merge only after review and required checks. Delete a feature branch only after verifying merge and no dependent work. Never delete main/develop or force-push shared branches. Use Conventional Commits and update status/roadmap/docs each milestone. No paid cloud provisioning, production deployment, destructive cloud action or live payments without explicit approval.

## Mandatory 14-product catalogue acceptance

The complete product portfolio is a mandatory acceptance scope, not an optional roadmap. Read [PRODUCT_CATALOGUE_REQUIREMENTS.md](PRODUCT_CATALOGUE_REQUIREMENTS.md) for the detailed capability requirements and [PRODUCT_CATALOGUE_COMPLETION_MATRIX.md](PRODUCT_CATALOGUE_COMPLETION_MATRIX.md) for evidence-based tracking. All 14 products must be independently usable, with product-specific UI, APIs/domain logic, persistent data/migrations, workflows, integrations, security, tests, reproducible demos, deployment/operations documentation and marketplace management. Catalogue presence, static dashboards, mock APIs, demo-only actions or generated configuration alone do not count as completion. Cross-product workflows must use documented versioned APIs/events. Preserve completed work and prioritize genuine product functionality over cosmetic enhancements. Production readiness is assessed separately and requires evidence; never infer it from implementation status.
