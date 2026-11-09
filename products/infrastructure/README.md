# Infrastructure & Cloud Engineering

The Infrastructure product currently provides a deterministic Azure, AWS and Google Cloud network-baseline package generator and a tenant-scoped persisted workspace management slice.

## Implemented platform capabilities

- Provider catalogue with supported regions and native remote-state backend examples.
- Deterministic network-baseline Terraform ZIP generation with SHA-256 integrity evidence.
- Strict provider, environment, region, project slug and private IPv4 CIDR validation; production configuration requires an approval flag.
- Tenant-admin-only infrastructure workspace create, list, read, update and archive endpoints under `/api/iac/workspaces`.
- Workspace records persist provider/environment/region, configuration JSON, package hash, optional project association and lifecycle status in PostgreSQL schema `platform_iac`.
- Workspace actions emit platform audit events and enforce tenant/project ownership.
- The Infrastructure Factory UI can save, load, update and archive workspaces through same-origin cookie-forwarding BFF routes.

## Workspace API

All workspace routes require an authenticated `tenant-admin` session.

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/iac/workspaces` | List active workspaces for the current tenant |
| POST | `/api/iac/workspaces` | Validate and persist a workspace |
| GET | `/api/iac/workspaces/{id}` | Read one active tenant-owned workspace |
| PUT | `/api/iac/workspaces/{id}` | Revalidate and update a workspace |
| POST | `/api/iac/workspaces/{id}/archive` | Archive a workspace without deleting its record |

A workspace save reuses the existing configuration generator to validate the provider configuration and calculate the deterministic package SHA-256. The API stores the configuration and integrity hash; it does not store the generated ZIP in the workspace row.

## Verification and execution boundaries

This increment is on feature branch `feature/infrastructure-workspaces-develop` and is not merged. Its GitHub Actions runs currently fail before any job steps are recorded, consistent with the repository's previously observed Actions initialization issue. No successful compile, test, migration, browser, or live-demo result is claimed.

The following remain unimplemented or unverified:

- Terraform CLI format/init/validate/plan execution and immutable plan artifact storage.
- Isolated Terraform workers, durable job orchestration, cancellation, retries and execution logs.
- Tenant-scoped provider identity/OIDC connections and secret rotation for cloud accounts.
- Policy evaluation, executable approval decisions, guarded apply/destroy and state locking/recovery.
- Provider resource inventory, drift detection, cost estimation, scheduled refresh and lifecycle operations.
- Full marketplace publishing, purchase entitlements, commercial fee collection and secure customer downloads for the first-party Infrastructure product.
- End-to-end local Compose/browser demonstration and cloud-provider sandbox verification.

The existing generator remains configuration-only. No Terraform command, cloud API, apply/destroy, production deployment or paid cloud resource is invoked. Never treat a saved workspace or generated package as deployed infrastructure.

The frontend contract test in `apps/web/e2e/console.spec.ts` covers the save/load/update/archive interaction against a deterministic mocked BFF response. It verifies the UI contract only; API persistence and authorization are covered separately by the API endpoint tests, which still require a successful CI or local test run.
