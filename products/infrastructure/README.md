# Infrastructure & Cloud Engineering

The Infrastructure product currently provides a deterministic Azure, AWS and Google Cloud network-baseline package generator and a tenant-scoped persisted workspace management slice.

## Included implementation

- Azure, AWS and Google Cloud provider roots.
- 51 Terraform module directories (19 Azure, 16 AWS, 16 GCP) composed into their provider roots.
- Repeatable typed inputs with stable keys for multiple resource instances.
- Dev, QA, staging and production example configurations.
- Remote state backend bootstrap/configuration examples.
- OIDC / workload identity federation pipeline templates.
- Azure bulk Web App and SQL database input support, managed identity and Key Vault access patterns.
- Existing platform network-baseline configuration generation and input validation.


## Implemented platform capabilities

- Provider catalogue with supported regions and native remote-state backend examples.
- Deterministic network-baseline Terraform ZIP generation with SHA-256 integrity evidence.
- Strict provider, environment, region, project slug and private IPv4 CIDR validation; production configuration requires an approval flag.
- Tenant-admin-only infrastructure workspace create, list, read, update and archive endpoints under `/api/iac/workspaces`.
- Workspace records persist provider/environment/region, configuration JSON, package hash, optional project association and lifecycle status in PostgreSQL schema `platform_iac`.
- Workspace actions emit platform audit events and enforce tenant/project ownership.
- The Infrastructure Factory UI can save, load, update and archive workspaces through same-origin cookie-forwarding BFF routes.
- Tenant administrators can enqueue Terraform validation for a saved workspace. Jobs are persisted in PostgreSQL and claimed by a separate worker container using PostgreSQL `FOR UPDATE SKIP LOCKED` so multiple workers do not claim the same pending job.
- The worker verifies the generated ZIP SHA-256, accepts only the generator's known file paths, enforces archive/file size limits, and runs `terraform fmt -check`, `terraform init -backend=false`, and `terraform validate`.
- The worker container runs as UID 10001, read-only root filesystem, dropped Linux capabilities, no-new-privileges, bounded PIDs/CPU/memory, and ephemeral work/tmp mounts. It is attached only to an internal Docker network shared with PostgreSQL and a constrained Squid proxy. The proxy permits HTTPS CONNECT only to registry.terraform.io and releases.hashicorp.com; Terraform receives those proxy variables but no cloud credentials.

## Workspace API

All workspace routes require an authenticated `tenant-admin` session.

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/iac/workspaces` | List active workspaces for the current tenant |
| POST | `/api/iac/workspaces` | Validate and persist a workspace |
| GET | `/api/iac/workspaces/{id}` | Read one active tenant-owned workspace |
| PUT | `/api/iac/workspaces/{id}` | Revalidate and update a workspace |
| POST | `/api/iac/workspaces/{id}/archive` | Archive a workspace without deleting its record |
| GET | `/api/iac/workspaces/{id}/jobs` | List recent tenant-owned validation jobs |
| POST | `/api/iac/workspaces/{id}/jobs/validate` | Queue an isolated Terraform validation job |
| GET | `/api/iac/workspaces/{id}/jobs/{jobId}` | Read validation job status and result |

A workspace save reuses the existing configuration generator to validate the provider configuration and calculate the deterministic package SHA-256. The API stores the configuration and integrity hash; it does not store the generated ZIP in the workspace row.

## Worker execution and safety boundaries

The worker performs formatting, provider initialization with `-backend=false`, and static Terraform validation only. Provider plugins may be downloaded from the Terraform Registry during initialization; the worker has no cloud credentials and does not execute `plan`, `apply`, `destroy`, remote-state operations, or cloud API provisioning. The generated package is server-generated and SHA-256 checked before extraction. Provider lockfile/checksum pinning and immutable image digests remain required supply-chain hardening work before production use.

Jobs are durable and recover interrupted executions on worker startup. Each job is limited to two attempts. A job is marked failed after a validation error or repeated interruption. This increment does not yet provide cancellation, manual requeue, multi-step plan execution, durable log streaming, or user-defined Terraform source execution.

## Verification and execution boundaries

This increment has been merged into `develop`. Hosted GitHub Actions runs still fail before any job steps are recorded, so no successful compile, test, migration, browser, or live-demo result is claimed. Its GitHub Actions runs currently fail before any job steps are recorded, consistent with the repository's previously observed Actions initialization issue. No successful compile, test, migration, browser, or live-demo result is claimed.

The following remain unimplemented or unverified:

- Immutable provider lockfile/checksum pinning, registry egress allowlisting, cancellation, manual requeue and durable execution log streaming.
- Terraform plan generation, policy evaluation, immutable plan artifact storage and approval workflows.
- Tenant-scoped provider identity/OIDC connections and secret rotation for cloud accounts.
- Policy evaluation, executable approval decisions, guarded apply/destroy and state locking/recovery.
- Provider resource inventory, drift detection, cost estimation, scheduled refresh and lifecycle operations.
- Full marketplace publishing, purchase entitlements, commercial fee collection and secure customer downloads for the first-party Infrastructure product.
- End-to-end local Compose/browser demonstration and cloud-provider sandbox verification.

The existing generator remains configuration-only. No Terraform command, cloud API, apply/destroy, production deployment or paid cloud resource is invoked. Never treat a saved workspace or generated package as deployed infrastructure.

The frontend contract test in `apps/web/e2e/console.spec.ts` covers the save/load/update/archive interaction against a deterministic mocked BFF response. It verifies the UI contract only; API persistence and authorization are covered separately by the API endpoint tests, which still require a successful CI or local test run.
