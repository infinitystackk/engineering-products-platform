# Platform API

## Current implementation

The ASP.NET Core 10 API in `EngineeringProducts.Api/` currently provides:
- `GET /`: service identity response.
- `GET /health/live`: process liveness; independent of PostgreSQL.
- `GET /health/ready`: readiness backed by PostgreSQL connectivity.
- EF Core 10 with the Npgsql provider.
- Environment-based database connection configuration.
- Explicit EF Core migrations; the API does not migrate the database at startup.
- Problem Details exception handling and a non-root multi-stage container image.
- Configured JWT bearer validation for Product Factory commands. Set `Authentication__Authority` and `Authentication__Audience`; vendor commands require a validated `sub` and `role=vendor`, and publication requires `role=product-publisher`.
- Vendor-owned draft creation, bounded multipart ZIP ingestion, manifest/digest/archive validation, private quarantine storage, and a publisher-only release transition that updates the public catalogue.
- Forward migration `20261107100000_AddProductPublishingWorkflow` adds ownership/lifecycle and immutable release evidence fields without rewriting earlier migrations.

Product Factory write routes:
- `POST /api/product-factory/products` with `{ "slug", "name", "description" }` creates a vendor-owned draft.
- `POST /api/product-factory/products/{productId}/versions` accepts `multipart/form-data` fields `manifest` (Product Manifest JSON) and `package` (ZIP bytes). The response is `200` for validated, `400` for a persisted rejected version, `404` for a product not owned by the caller, `409` for duplicate versions, or `413` when the configured upload cap is exceeded.
- `POST /api/product-factory/products/{productId}/versions/{version}/publish` requires the publisher role, revalidates the private artifact, and then exposes release metadata in the public catalogue. Published version bytes and digest are not editable through these routes.

Product archives are never extracted or executed. The current filesystem artifact adapter is private local/demo storage, not a production object-storage or malware-scanning integration. Configure `ArtifactStorage__RootPath` on a persistent private volume. There is no artifact download endpoint yet.

The API does not automatically migrate the database at startup. Apply reviewed EF migrations separately before starting the API.

## Local run

Install the .NET 10 SDK and Docker Compose v2. Start PostgreSQL with `make db-up`, then export the connection string described in [database migrations](../../docs/development/database-migrations.md).

Run the API:

```sh
dotnet run --project services/api/EngineeringProducts.Api
```

## Tests and migrations

- `make api-test`: run API tests; endpoint tests use an isolated test-only in-memory provider and synthetic test authentication.
- `make db-migrate`: apply reviewed migrations explicitly.

Keep transport endpoints thin. Add application use cases and module boundaries as business behavior is introduced.

## Shared platform foundation — implementation candidate

The shared-platform foundation is integrated into develop by PR #16 (commit 874d2e551d635a83cc7a9c84a5631e6055998b42). The following API-backed foundations are available in develop.

### Identity and tenant workspaces

- POST /api/identity/register and POST /api/identity/login are enabled only in Development and Testing. Passwords are hashed with ASP.NET Core's password hasher; successful authentication sets a short-lived HttpOnly session cookie.
- POST /api/identity/logout, GET /api/identity/me, and GET /api/identity/tenant provide session/account operations.
- /api/workspaces provides tenant-scoped project and environment create/list/update/archive operations. Project and environment queries derive tenant scope from validated claims; cross-tenant project reads return 404.
- External bearer JWT validation remains available for Product Factory vendor/publisher roles. The authentication selector prefers an explicit Authorization bearer header over a local session cookie.
- The local identity flow is a development foundation, not a complete production identity provider. Email verification, password recovery, MFA, refresh-token rotation, server-side session revocation, multi-organization memberships and production OIDC account provisioning remain outstanding.

### Integration and secret vault

- /api/secrets supports tenant-scoped create/list/delete. Secret values are encrypted with AES-256-GCM; list/create responses expose metadata only and there is no secret-reveal endpoint.
- Configure Secrets:EncryptionKey as a base64-encoded 32-byte key (environment variable SECRETS__ENCRYPTIONKEY / Compose SECRETS_ENCRYPTION_KEY). Generate a local-only key with openssl rand -base64 32; keep it in an ignored .env file or a deployment secret manager. Without a valid key, secret creation returns 503.
- /api/integrations stores tenant-scoped provider configuration and references a secret-vault record. Providers are allowlisted. Integration status "configured" means metadata and secret reference are stored; it does not claim a live provider connection or successful credential validation.
- Key rotation, cloud secret-manager adapters, provider-specific OAuth flows and live connection checks remain outstanding.

### Workflows, jobs, approvals, policy and notifications

- /api/workflows stores immutable versioned definitions. The initial v1.0 workflow contract supports a bounded list of notification.create steps.
- POST /api/workflows/{id}/runs persists and queues a job. The API-hosted worker executes notification steps, persists job status/result, and recovers pending and stale-running jobs on process startup.
- /api/jobs/{id} returns tenant-scoped execution state. The current queue is in-process and intended for the local single-instance POC; multi-replica execution requires a shared durable broker and atomic job leasing.
- /api/approvals supports tenant-admin approval requests and decisions. The requester cannot approve their own request; decisions create in-app notifications and audit events.
- POST /api/policies/evaluate exposes a deterministic baseline policy: unsupported actions are denied and production/destructive operations require approval. This is not yet a configurable policy-as-code engine and does not execute operations.
- /api/notifications lists notifications for the authenticated subject and supports marking them read. GET /api/audit provides a tenant-admin, tenant-scoped, read-only audit query. Email/webhook delivery adapters and templates remain outstanding.

### Tenant artifact registry

- /api/artifacts supports tenant-admin upload and metadata listing. Uploads are size-bounded, stored under generated private filesystem keys, SHA-256 hashed, and versioned per tenant/name.
- GET /api/artifacts/{id}/download enforces tenant authorization and verifies the stored SHA-256 before returning the file as an attachment.
- The current filesystem adapter is local/demo storage. Production private object storage, signed URLs, retention/lifecycle policy, malware scanning and cross-region durability are not implemented.

Apply the additive EF migrations explicitly before using these APIs. The migrations are:
- 20261107100000_AddPlatformIdentity
- 20261107120000_AddTenantWorkspaces
- 20261107150000_AddIntegrationAndSecretVault
- 20261107160000_AddWorkflowJobsApprovalsNotifications
- 20261107170000_AddTenantArtifactRegistry

These APIs are integrated into develop. They are a verified local/CI POC, not a production deployment; the limitations above remain applicable.

### Kubernetes Management — first operational slice

- Tenant-admin-only `/api/kubernetes/clusters` supports registration, listing, credential rotation, connection testing, read-only inventory, snapshot history and disabling a connection.
- Cluster bearer tokens are encrypted with the existing AES-256-GCM secret vault. The cluster API returns neither token nor secret ID. Use the existing `SECRETS__ENCRYPTIONKEY` configuration and rotate short-lived Kubernetes service-account tokens through the credential endpoint.
- Configure an explicit hostname allowlist with `KUBERNETES__ALLOWEDHOSTS__0`, `KUBERNETES__ALLOWEDHOSTS__1`, etc. Endpoints must be HTTPS origins on port 443 or 6443. Redirects are disabled and normal TLS validation remains enabled. Apply outbound network restrictions as defense in depth.
- The generic REST adapter reads `/version`, namespaces, nodes, pods and deployments. Inventory responses are limited to 2 MiB and 500 items per resource kind. Snapshots and audit events are persisted.
- Apply `20261107180000_AddKubernetesManagement` using the reviewed migration workflow before starting the API.
- The read-only service-account RBAC manifest and onboarding guide are in `deploy/kubernetes/engineering-platform-readonly-rbac.yaml` and `docs/products/kubernetes/README.md`.
- The first slice does not yet provide provider-specific AKS/EKS/GKE provisioning, kubeconfig/client-certificate auth, private CA upload, manifest mutation, Helm operations or Argo CD integration. A Playwright mock journey is not evidence of a live cluster connection.
- Cluster connections optionally carry a `ProjectId`; the API verifies the active project belongs to the caller tenant before persisting the connection.
- Inventory history retains at most 50 snapshots per cluster; older snapshots are removed atomically with the next successful inventory capture.
