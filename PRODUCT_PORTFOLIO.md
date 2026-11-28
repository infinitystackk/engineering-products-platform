# Engineering Product Portfolio

This catalogue separates repository capabilities from the intended product vision. A product is not production-complete merely because a console route or plan validator exists. See [PRODUCT_ACCEPTANCE_REPORT.md](PRODUCT_ACCEPTANCE_REPORT.md) for evidence and gaps.

## Existing delivery packages

The original offline candidates and AI & Data package remain intact. All delivery packages are private candidates; their package checks do not equal release approval. The Azure DevOps candidate v1.0.7 has local test and extracted-package evidence, but remains `PARTIAL` and unpublished because malware scanning and external verification are unresolved.

| Package | Actual function | Category | Boundary |
|---|---|---|---|
| Engineering Issue Triage CLI | Summarizes a local CSV export of issues and highlights stale open work. | Product Factory / productivity | No live issue tracking, worker reconciliation, or repository mutation. |
| Credential Tripwire | Offline heuristic scan of a source tree with redacted findings. | Security | Not a substitute for a maintained secret scanner; no provider integration. |
| Image Baseline Guard | Static Dockerfile checks for selected risky patterns. | DevOps / containers | Does not build or inspect container images. |
| Service Readiness Probe | Bounded HTTP(S) readiness checks against one configured endpoint. | Monitoring / observability | Does not collect fleet metrics, logs, traces, SLOs, or alert state. |
| Environment Contract Auditor | Compares documented environment keys with dotenv-style input without printing values. | DevOps / configuration | Does not evaluate shell syntax or verify secret values. |
| Engineering AI & Data | Versioned product package with one tested offline AIOps signal-analyzer CLI candidate. | AI & Data | MLOps, LLMOps and DataOps have no installable solution yet; the AIOps candidate has no cloud collector, causal root cause engine, alert adapter or remediation integration. |
| Azure DevOps Pipeline Variable Search | PowerShell 7 read-only CLI for accessible projects, build definitions and variable groups; optional configured pipeline YAML scan; names-only JSON/CSV results with scan completeness. | DevOps | Private, unpublished candidate `1.0.7`; 18 Pester tests pass, PSScriptAnalyzer has zero Error/Warning findings, and extracted package/SBOM acceptance plus no-database Product Factory verification pass. Malware scanning is unavailable and no real Azure DevOps organization or remote CI has been exercised. |

Packages live under `products/`; their distributable ZIPs and checksum manifest live under `artifacts/delivery-products/`. Product source and ZIPs are not overwritten by marketplace registration.

## Product portfolio

| Product | Current capability | Current classification |
|---|---|---|
| DevOps | GitHub Actions workflows and an API validator for a provider-neutral pipeline plan (not executed); an independently packaged PowerShell Azure DevOps variable-search candidate has passed Pester and extracted-package checks, but has not run against an Azure DevOps organization. | Partial foundation; candidate private and unpublished |
| Infrastructure as Code | Validates a constrained multi-cloud plan declaration and generates a limited network baseline configuration. It does not plan/apply against a cloud account. | Partial foundation |
| ArgoCD & GitOps | Portfolio/workspace presentation only; no ArgoCD API adapter. | Not implemented |
| Helm | Portfolio/workspace presentation only; no chart render, validate, install, or release API. | Not implemented |
| Monitoring | Readiness probe CLI package and platform liveness/readiness endpoints. No Prometheus/Grafana/log/trace backend. | Limited foundation |
| AI & Data (AIOps, MLOps, LLMOps, DataOps domains) | One versioned product with one package-validated offline AIOps candidate; the public page shows the four domains and release availability but hides private candidate details. MLOps, LLMOps and DataOps have no installable solutions. | Partial private candidate; not production-ready or published |
| DBOps | PostgreSQL is used by the platform, with EF migrations and a database readiness check. No customer database inventory, backups, restore, performance, or migration approval product. | Limited foundation |
| Product Factory | Tenant-scoped issue research/evidence, rules-based validation, human scoring/proposal, one fixed template build, package inspection, private draft and submission. Builds are not OS-isolated and there is no autonomous agent fleet. | Partial foundation |

## AI & Data domain assessment

MLOps, LLMOps, and DataOps have no installable solutions in this release. The product does not yet provide data pipeline orchestration, data quality execution, lineage, dataset versioning, data observability, model lifecycle management, LLM provider routing, RAG, prompt evaluation, or token/cost tracking. DBOps remains a distinct narrow database foundation; it must not be presented as satisfying DataOps.

## Marketplace lifecycle

The marketplace has a public published-only catalogue, Development simulated commerce, entitlement-checked local artifact delivery, tenant-admin product drafts and ZIP uploads, reviewer decisions, and separately authorized publication. New owner uploads are archive-inspected and checksum-verified. They are not scanned for malware; approval stays blocked until actual malware and test evidence are recorded. Platform-seeded legacy candidates have no tenant owner and remain platform-managed.

## AI & Data product details

The private candidate manifest is `products/ai-data/engineering-ai-data/PRODUCT.json`; its v1.0.2 ZIP passed extracted-package verification but remains `PARTIAL` because malware scanning is unavailable. The public `/ai-data` page displays only the four domain names and says no AI & Data release is currently published. Candidate details are not serialized into that public page. The candidate has not been approved or published.
