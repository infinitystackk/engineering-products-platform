# Platform Product Requirements — Master Delivery Contract

**Status:** Proposed governing delivery contract  
**Applies to:** Marketplace, all 14 engineering products, first-party products, vendor products, administration, AI capabilities, billing, security, delivery and operations.  
**Relationship:** Extends (does not silently replace) `PROJECT_SPECIFICATION.md`, `PRODUCT_CATALOGUE_REQUIREMENTS.md` and `PRODUCT_CATALOGUE_COMPLETION_MATRIX.md`. If requirements appear inconsistent, stop, record the conflict in an ADR/issue, and obtain an explicit product-owner decision before implementation. Do not silently weaken an existing mandatory requirement.

## 1. Product vision and operating model

Build a multi-vendor engineering software marketplace and product platform. Any eligible user/vendor can submit an engineering solution as:
- a ZIP package uploaded through the web/API; or
- a Git repository URL from a supported provider.

A submission is untrusted until inspected, built/tested in an isolated environment, scanned, reviewed where required, versioned and explicitly published. A published listing is discoverable and purchasable subject to entitlement and licensing rules.

The platform also publishes and maintains its own first-party products in every one of the 14 catalogue categories. First-party products must use the same quality, security, release, entitlement and support lifecycle as vendor products, while ownership, revenue attribution and administrative controls clearly identify them as platform-owned. Do not populate first-party listings with empty shells or demo-only dashboards.

The platform is AI-enabled across the experience. AI is an assistive capability with explicit user control, provider configuration, data protection, audit, usage/cost limits and deterministic non-AI fallbacks. AI output must never silently trigger infrastructure changes, purchases, publication, destructive actions or production deployment.

## 2. Governing requirements and conflict control

The following documents remain authoritative together:
1. `docs/PROJECT_SPECIFICATION.md` — architecture, security, shared platform and branch/deployment safety.
2. `docs/PRODUCT_CATALOGUE_REQUIREMENTS.md` — mandatory capabilities for all 14 products.
3. `docs/PRODUCT_CATALOGUE_COMPLETION_MATRIX.md` — evidence-based implementation status.
4. This document — marketplace business model, vendor ingestion, first-party products, AI, commercial rules, and the reference-product delivery contract.

Rules:
- Preserve completed work and existing APIs/contracts unless an approved migration plan says otherwise.
- Do not mark a capability complete because a route, screen, fixture, mock, generated file or metadata record exists.
- Every requirement must map to implementation, API/data contract, UI workflow, tests, documentation and evidence.
- Keep a requirement traceability matrix: requirement ID, owning module, API/UI/data changes, tests, status, evidence/commit, unresolved decisions.
- Resolve conflicts explicitly in an ADR before code is merged. Never invent a default that changes money, permissions, retention, data ownership or destructive behavior.
- Keep the completion matrix conservative and update it in the same PR as functional changes.

## 3. Marketplace participants and ownership

### 3.1 Customer
- Register/login, verify identity as configured, manage profile and organizations.
- Browse/search/filter products, compare versions/features/compatibility, view pricing, vendor/owner, support, documentation and security evidence.
- Purchase, view orders/invoices, access entitlements, download authorized releases, receive updates and request refunds/support under policy.
- Manage AI preferences and data-sharing/retention controls.

### 3.2 Vendor
- Create vendor profile and complete required verification/onboarding.
- Submit a product using ZIP or Git URL; view validation/build/scan/review progress and actionable errors.
- Manage drafts, versions, metadata, screenshots, docs, compatibility, release notes, pricing, license terms, support policy and publication status.
- View listing fees, purchases, platform commission, refunds/chargebacks, payout ledger and reconciliation.
- Update, deprecate or withdraw versions subject to existing customer entitlements, security holds and audit history.
- Vendor may access only its own products, builds, artifacts, sales and payout data.

### 3.3 Platform owner / administrator
- Manage users, organizations, vendors, products, categories, moderation, pricing policy, fees, taxes configuration, payments, orders, refunds, disputes, entitlements, payouts, AI providers/policies, integrations, workers, queues, storage, audit, backups and operations.
- Publish platform-owned first-party products in every category.
- Clearly distinguish first-party from vendor products in UI, APIs, accounting and reports.
- Use privileged actions with least privilege, step-up authentication where configured, reason capture, immutable audit and separation of duties for sensitive financial/security actions.

## 4. Product submission and supply-chain lifecycle

### 4.1 ZIP submission
- Enforce configurable maximum size, archive entry count, decompressed size, compression ratio, path depth and processing timeout.
- Reject path traversal, absolute paths, symlinks/hardlinks and unsupported special files; prevent zip bombs and parser resource exhaustion.
- Validate required manifest/schema, product identity, semantic version, license, declared runtime, supported platforms, dependencies, entrypoints, permissions and required documentation.
- Compute cryptographic digest on ingestion and verify it at every transfer/publish/download boundary.
- Store privately in quarantine. Never execute an uploaded archive in the API process or on a privileged worker.

### 4.2 Git URL submission
- Support allowlisted Git providers initially; provider adapters must be extensible.
- Validate URL scheme/host/repository identity and requested ref; reject local paths, file URLs, private network targets, metadata endpoints, credential-bearing URLs and SSRF redirects.
- Clone only in isolated ephemeral workers with bounded depth/size/time and no ambient credentials.
- Pin the exact commit SHA. Record repository URL, provider, ref, commit SHA, subdirectory (if allowed), fetched timestamp and content digest.
- Use narrowly scoped, encrypted, revocable provider credentials for private repositories; never persist raw tokens in logs, manifests or job payloads.
- Rebuilds must reference an immutable commit, not a moving branch name.

### 4.3 Validation, build and publication
- Pipeline: submitted -> quarantined -> inspected -> manifest validated -> build/test -> security/license/dependency scans -> SBOM/provenance -> publisher review -> published or rejected.
- Run untrusted source only in disposable sandbox workers with non-root identity, no host mounts, no Docker socket, restricted egress, resource quotas, timeout, ephemeral filesystem and no production secrets.
- Use a durable job queue with leases, idempotency, retries/backoff, dead-letter handling, cancellation and operator visibility.
- Generate SBOM (for example SPDX or CycloneDX), dependency/license findings, malware/secret scan results, provenance and signed immutable artifacts.
- Human approval is required for public publication unless a narrowly scoped, audited policy explicitly permits automation.
- Keep immutable release versions and audit all state transitions. A security finding can block, quarantine, revoke or delist a release without deleting evidence.
- Customer download is entitlement-checked server-side and delivered using short-lived, revocable signed URLs with rate limits and audit.

## 5. Marketplace economics and commercial contract

All initial reference prices and fees are denominated in **USD**. Store money as integer minor units (cents) with ISO currency; never use floating-point arithmetic.

### 5.1 Initial reference prices
- Infrastructure & Cloud Engineering first-party reference product: **$20.00 USD**.
- FinOps & Cloud Cost Management first-party reference product: **$50.00 USD**.
- These are initial reference prices, not hardcoded universal category prices. Vendors may set their own permitted listing prices and the platform owner may configure first-party prices. Display currency conversion only as a clearly labelled estimate; settle in the configured transaction currency.

### 5.2 Vendor publication fee
- Charge **0.5% of the listing's published price** when a new listing/version is first approved and published.
- Calculate with integer minor units and a documented rounding rule (round half up to the nearest cent); record the price snapshot, rate, calculated fee, currency, fee status and idempotency key.
- The fee is charged once per publishable listing/version event according to the fee policy. Draft saves, failed validation and rejected submissions do not incur a publication fee.
- A price change alone does not retroactively change an already assessed fee. Re-publication/relisting rules must be explicit and auditable.
- If the computed amount is below one cent, apply the documented minimum/rounding policy consistently; do not silently charge a different amount.

### 5.3 Purchase commission
- Charge **5% of the completed purchase item subtotal** as the platform commission.
- Compute commission per order line from the immutable purchase price snapshot, record the exact rate/base/rounding result and preserve the original vendor net amount.
- Refunds and chargebacks reverse or adjust the commission proportionally and create ledger entries; never rewrite historical transactions.
- Taxes, payment processor fees, currency conversion costs and payout fees must be separately itemized. Do not silently treat them as part of the 5% commission.
- For first-party products, attribute gross revenue and platform share to the platform owner; do not create a fictitious external-vendor payout.

### 5.4 Billing, ledger and payouts
- Use a double-entry or equivalently auditable append-only financial ledger. Every charge, fee, commission, refund, dispute, payout and adjustment has a unique idempotency key and immutable source reference.
- Separate listing fees from purchase commission in reporting and receipts.
- Payment provider is abstracted; sandbox mode first. Verify webhook signatures, replay protection, event idempotency and reconciliation before updating order/entitlement state.
- No live payment collection, vendor payout or financial settlement until payment provider, legal entity, tax, KYC/KYB, refund, dispute, currency and payout policies are approved and configured.
- Do not store card PAN/CVV. Use provider-hosted/tokenized payment flows.
- Admin fee changes are versioned and effective-dated; old orders retain their original snapshots.

### 5.5 Worked examples (USD, before separately itemized taxes/provider fees)
- $20.00 listing: publication fee = $0.10; a completed $20.00 purchase yields $1.00 platform commission and $19.00 vendor gross proceeds before other separately itemized deductions.
- $50.00 listing: publication fee = $0.25; a completed $50.00 purchase yields $2.50 platform commission and $47.50 vendor gross proceeds before other separately itemized deductions.

## 6. First-party product portfolio

The platform owner must publish a substantive, maintained first-party product in each of these categories, not merely a category card:
1. Infrastructure & Cloud Engineering.
2. DevOps Automation.
3. Kubernetes Management.
4. Helm Management.
5. GitOps Delivery.
6. Monitoring & Observability.
7. Security & DevSecOps.
8. Product Factory.
9. Platform Engineering.
10. FinOps & Cloud Cost Management.
11. DBOps & Data Operations.
12. MLOps.
13. LLMOps.
14. AIOps.

Each first-party product uses the same release, scan, version, documentation, support, entitlement and audit path as vendor products, with explicit `owner_type=platform` (or equivalent canonical ownership). Platform-owned products cannot be represented as vendor-submitted products.

## 7. AI-native platform requirements

- Provide an AI gateway abstraction for approved model providers, model/version selection, tenant policy, rate limits, token/cost budgets, timeouts, retries, fallback and usage telemetry.
- AI features may assist with IaC authoring/explanation, architecture recommendations, Terraform plan summaries, policy findings, troubleshooting, documentation, pipeline authoring, cost optimization, security triage, product discovery and support.
- AI must cite/identify the source context used when practical, show uncertainty, distinguish generated suggestions from verified facts and allow user review/editing.
- Never send secrets, private keys, access tokens, payment data or unredacted sensitive logs to a model. Redact and minimize data; enforce provider retention/training policy and tenant isolation.
- No AI suggestion can execute Terraform apply/destroy, cloud changes, deployment, refunds, payout, publication or permission changes without explicit user confirmation and the normal authorization/policy/approval workflow.
- Record model/provider/version, request purpose, tenant/user, token/cost usage, latency, policy outcome and redacted audit metadata. Apply configurable retention and deletion controls.
- Provide non-AI fallbacks for core workflows. AI outage must not block ordinary listing, checkout, validation, plan review or operations.

## 8. Reference product: Infrastructure & Cloud Engineering

Infrastructure is the first complete reference implementation and architecture template for the remaining 13 products. It must be independently usable and satisfy every per-product completion requirement in `PRODUCT_CATALOGUE_REQUIREMENTS.md`.

### 8.1 User journeys
1. Discover first-party Infrastructure product, view capabilities/pricing/docs/security evidence and acquire sandbox entitlement.
2. Connect a cloud account using supported OIDC/workload identity federation or least-privilege credentials stored only in a secret manager.
3. Create organization/project/environment and select Azure, AWS or GCP.
4. Select a versioned, reviewed module/template; configure typed inputs using schema validation and safe defaults.
5. Generate a reproducible project package and inspect files, variables, outputs, dependencies and estimated cost.
6. Run formatting, initialization, validation, static security checks, policy-as-code and cost estimation without applying resources.
7. Create an immutable plan bound to source revision, provider account, workspace, state version, variables digest and tool/module versions.
8. Review plan changes, risk/destructive actions, policy results, cost deltas and AI explanation; request approval where required.
9. Execute only through an isolated worker with short-lived credentials, environment approval, policy pass, concurrency/state lock and explicit confirmation.
10. Track execution logs/status; cancel safely where supported; persist inventory and outputs.
11. Detect drift, reconcile actual inventory, produce cost/health/security insights and recommend remediation.
12. Destroy only with explicit elevated confirmation, dependency checks, backup/state protection, policy approval and audit trail.

### 8.2 Provider and IaC scope
- AWS, Azure and GCP support with provider-specific capabilities and documented feature parity differences.
- Terraform/OpenTofu module and root-module support with pinned tool/provider/module versions.
- Versioned modules for network, identity, compute, storage, databases, Kubernetes, observability and security foundations.
- Separate dev, QA, staging and production configuration; do not conflate environment aliases without an explicit mapping.
- Remote state with encryption, locking, versioning, backup and tenant/environment isolation. State access must be least-privilege and audited.
- OIDC/WIF preferred; short-lived credentials; no secrets in state variables, logs, generated ZIPs or Git history.
- Module catalogue includes source, immutable version/revision, provider, inputs, outputs, examples, dependencies, docs, tests, policy metadata and deprecation status.
- Validate every supported module/root independently and validate generated packages in CI.

### 8.3 Infrastructure lifecycle and safety
- Plan/apply/destroy are separate permissions and API operations.
- Apply requires a fresh plan, matching source/config/state digest, policy pass, approvals and explicit confirmation. Stale plans are rejected.
- Enforce state locking, idempotency, concurrency limits, timeouts, retries only when safe, cancellation and worker recovery.
- Protect production with protected environments, separation of duties, change windows and approval policies.
- Destructive actions require impact summary, resource inventory, backup/state checks and typed confirmation.
- No implicit cloud provisioning during product onboarding or demos. Sandbox credentials/accounts are explicit.
- Record actor, tenant, project, account, region, environment, module versions, plan digest, approval, execution logs, outputs, resource IDs, cost estimate, result and correlation ID.
- Support import/adoption and drift detection; do not overwrite resources that were not provisioned/managed by the platform without an explicit adoption flow.

### 8.4 Infrastructure product UI
- Overview: account/connection health, environments, resource inventory, recent plans/runs, drift, policy/security findings, cost and usage.
- Cloud connections: provider, account/subscription/project, identity mode, permissions test, expiry/rotation and status (never reveal secret values).
- Module catalogue: search/filter, provider, category, version, compatibility, security status and docs.
- Environment/workspace management: state backend, locking, variable sets, policy and approvals.
- Visual configuration builder with schema-driven fields and advanced editor; preserve exact generated files.
- Plan review: resource add/change/destroy summary, before/after values, policy findings, cost delta, AI explanation and approval history.
- Run history: immutable logs, outputs, resource inventory, status and rollback/recovery guidance.
- Drift/cost/security pages with real provider-derived data clearly distinguished from estimates or sample data.
- Admin controls for module approval, provider policy, execution limits, worker health and audit.

### 8.5 Required APIs and domain boundaries
Provide versioned, tenant-scoped contracts for:
- cloud connections and permission tests;
- provider capability discovery;
- module/template catalogue and immutable versions;
- environments, workspaces and state backend configuration;
- variable sets and secret references;
- validation jobs and results;
- plan creation, retrieval, approval and expiry;
- apply/destroy execution, cancellation and logs;
- inventory and resource detail;
- drift scans and findings;
- cost estimates and actual billing references;
- policy bundles and evaluation;
- audit events and notifications.

Keep domain/application logic independent of ASP.NET Core, EF Core and provider SDKs. Provider adapters implement stable interfaces. Persist job state and state locks; do not rely on process-memory queues as the only source of truth.

### 8.6 Infrastructure product acceptance tests
A release cannot be marked complete until automated tests prove:
- tenant A cannot read, plan, execute, inspect state or download artifacts for tenant B;
- unsupported provider/module/version/input and invalid manifest are rejected;
- archive and Git ingestion defenses reject traversal, zip bombs, SSRF, malicious redirects and oversized repositories;
- module and generated package fmt/init/validate/security/policy tests pass;
- secrets are redacted and never returned in APIs/logs/artifacts;
- plan is immutable, digest-bound, expires, and is rejected after source/config/state drift;
- apply is impossible without permission, policy pass, approval and explicit confirmation;
- duplicate/replayed requests and webhooks are idempotent;
- state lock prevents conflicting execution and is recovered safely after worker failure;
- failed/cancelled jobs preserve logs and do not falsely report success;
- destroy requires elevated authorization and typed confirmation;
- audit records every sensitive state transition;
- real provider sandbox workflow is demonstrated for each provider claimed as supported, otherwise mark that provider capability unverified;
- local demo runs end to end without real cloud credentials and labels all simulations;
- production-like deployment, backup/restore, secret rotation and operational alert checks are documented and tested.

## 9. Reference-product implementation standard for the other 13 products

After Infrastructure is complete, use its proven module boundaries, UX patterns, tenant/auth, audit, worker, approval, secrets, integration, test and documentation conventions as a template. Do not copy infrastructure-specific domain logic. Each product still needs its own domain model, provider adapters, workflows, acceptance tests and independent end-to-end demo.

The 13 other products remain mandatory and must satisfy their complete category requirements in `PRODUCT_CATALOGUE_REQUIREMENTS.md`, including actual execution/integration where applicable. A shared dashboard or shared worker alone does not count.

## 10. Security, privacy and operational controls

- Tenant isolation at API, query, job, artifact, cache, search, AI context, billing and audit layers.
- Deny-by-default RBAC/ABAC with product/action/environment scopes and least privilege.
- OIDC/SSO, MFA support, secure session lifecycle, CSRF protection where applicable, rate limits and account recovery.
- Managed secret storage, envelope encryption, key rotation and no secret-bearing telemetry.
- Supply-chain security: pinned actions/dependencies, signed artifacts, SBOM, provenance, vulnerability remediation and secure build isolation.
- Durable queue, worker leases, dead-letter queue, retry budgets, idempotency and operator controls.
- Structured logs, traces, metrics, health/readiness, SLOs, alerting, backup/restore, disaster recovery and retention.
- Admin/security/financial actions are reasoned, attributable and immutable in audit.
- Data export/deletion and retention rules must account for legal, accounting, fraud and security obligations.

## 11. Engineering quality and release gates

Every product increment must include:
- requirement IDs and traceability;
- domain/API/data changes with migrations and backward compatibility;
- UI state/loading/error/empty/success behavior and accessibility;
- authorization and tenant-isolation tests;
- unit, integration, contract and end-to-end tests as appropriate;
- reproducible local demo and seed data clearly labelled;
- CI evidence for the exact commit;
- security/dependency/IaC scans and reviewed exceptions;
- operational docs, configuration examples and rollback plan;
- completion-matrix evidence and known limitations.

Branch policy: feature branch -> PR to `develop` -> green required checks/review -> merge to `develop` -> release PR to `main` after integration and acceptance evidence. Never merge merely to satisfy a request if checks are missing, red, or unable to initialize. Never bypass safety controls or claim tests that were not run.

## 12. Delivery sequence

1. Confirm source-repository access and reconcile the Terraform source of truth.
2. Complete the Infrastructure reference product and its first-party marketplace listing.
3. Prove local end-to-end workflows and isolated sandbox provider workflows for every claimed provider.
4. Complete shared marketplace ingestion, billing/ledger/entitlements and admin capabilities needed by all products.
5. Implement first-party products and vendor workflows category by category, reusing only proven shared patterns.
6. Complete cross-product workflows and production-readiness assessment.
7. Promote through `develop` and `main` only after evidence-backed gates.

## 13. Open decisions that must not be guessed

Track and obtain owner decisions for:
- payment provider, legal seller entity, tax handling, KYC/KYB, refund/chargeback and vendor payout jurisdiction;
- whether publication fee applies to each version, each listing, or only first publication (this specification defaults to each approved new listing/version event);
- minimum publication fee and rounding treatment for prices below $0.01 fee threshold;
- supported settlement currencies and currency conversion policy;
- vendor subscription/commission exceptions, free products, coupons, trials and refunds;
- exact supported Git providers and private-repository credential flow;
- approved model providers, model data retention/training policy and AI budget defaults;
- production cloud sandbox accounts, allowed regions/services, quotas and spend ceilings;
- state backend/provider, retention, recovery objectives and separation-of-duty roles;
- regulatory, privacy, data residency and retention obligations.

No unresolved decision may be filled with a fake integration, unsafe default or hardcoded secret. Document approved decisions in ADRs and update this contract and tests when the owner changes policy.
