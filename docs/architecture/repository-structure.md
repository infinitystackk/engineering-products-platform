# Repository Structure and Ownership

The repository is organized by deployable application, product domain, shared contracts, infrastructure, tests, and operational documentation. Add files with a clear owner; do not create empty placeholder implementations.

| Path | Ownership |
|---|---|
| `apps/web/` | Customer storefront, catalogue browsing, account and purchase experience |
| `apps/admin/` | Administrative user interface |
| `services/api/` | ASP.NET Core modular-monolith API and application/domain modules |
| `services/product-factory/` | Python orchestration for validation, builds, scans, packaging, and release evidence |
| `products/cloud-engineering/` | Cloud engineering products |
| `products/infrastructure/` | Infrastructure-as-Code products |
| `products/devops-cicd/` | DevOps and CI/CD products |
| `products/docker-kubernetes/` | Docker and Kubernetes products |
| `products/gitops-platform/` | GitOps and platform engineering products |
| `products/mlops/` | MLOps products |
| `products/aiops/` | AIOps products |
| `products/llmops/` | LLMOps and AI engineering products |
| `shared/schemas/` | Versioned JSON schemas, including product manifests |
| `shared/contracts/` | Cross-module and integration contracts |
| `shared/templates/` | Reusable product and project templates |
| `infrastructure/docker/` | Container build assets |
| `infrastructure/terraform/` | Platform network-baseline roots plus the pinned `multi-cloud/` Terraform submodule (Azure, AWS, GCP) |
| `infrastructure/deployment/` | Deployment configuration and operational manifests |
| `tests/unit/` | Fast isolated unit tests |
| `tests/integration/` | Database and service integration tests |
| `tests/end-to-end/` | User journey tests |
| `tests/security/` | Security and abuse-case tests |
| `docs/` | Architecture, development, deployment, security, and product guides |
| `scripts/` | Deterministic developer and maintenance scripts |
| `.github/workflows/` | CI and release automation |
| `.github/ISSUE_TEMPLATE/` | Issue templates |

Cross-cutting root files define contributor workflow, security policy, agent instructions, environment examples, and project progress. Product-specific implementation belongs in its category directory, not in platform service modules.
