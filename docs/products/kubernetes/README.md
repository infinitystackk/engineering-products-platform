# Kubernetes Management — cluster connection and read-only inventory

## Scope delivered

This increment provides a tenant-admin-only Kubernetes product slice:
- Tenant-scoped cluster registration, listing and disable; optional active-project association is validated against the caller tenant.
- Service-account bearer token encryption through the existing AES-256-GCM secret vault; API responses never include the token or secret ID.
- Credential rotation without exposing the stored value.
- Explicit operator hostname allowlisting, HTTPS-only endpoints, ports 443/6443, redirects disabled and normal TLS certificate validation.
- Live `/version`, namespaces, nodes, pods and deployments reads through the Kubernetes REST API.
- Bounded 2 MiB response payloads and 500 records per resource kind.
- Persisted inventory snapshots, cluster connection metadata and audit events.
- User Portal workspace and same-origin cookie-forwarding BFF.

This is a generic Kubernetes REST adapter. It does not yet claim provider-specific AKS/EKS/GKE provisioning, kubeconfig/client-certificate support, private CA upload, workload mutation, manifest apply, Helm release execution or Argo CD operations.

## Required operator configuration

Allowlist only API hostnames the platform is explicitly permitted to contact. Configure ASP.NET Core indexed environment variables, for example:

```sh
KUBERNETES__ALLOWEDHOSTS__0=api.dev.example.internal
KUBERNETES__ALLOWEDHOSTS__1=api.staging.example.internal
```

The endpoint must be an HTTPS origin with no user info, query, fragment or path and use port 443 or 6443. The API container must trust the cluster API TLS certificate through the operating-system trust store. Do not disable certificate validation. Enforce outbound network policy as an additional control; hostname allowlisting is not a substitute for network egress restrictions or DNS controls.

The existing secret vault must be configured:
- `SECRETS__ENCRYPTIONKEY`: base64-encoded 32-byte AES-256 key.
- Use a deployment secret manager in production; do not commit the key or put it in source-controlled compose files.
- Existing vault limitation applies: key version 1 only; plan and test rotation of the platform encryption key separately.

## Create a least-privilege Kubernetes identity

Apply the included read-only RBAC manifest with a cluster administrator:

```sh
kubectl apply -f deploy/kubernetes/engineering-platform-readonly-rbac.yaml
kubectl -n engineering-platform-system create token engineering-platform-reader --duration=1h
```

Copy the generated short-lived token into the Kubernetes Management registration form. The token is sent over HTTPS to the platform API, encrypted before persistence, and is not returned by list/create/rotation endpoints. Rotate the service-account token before it expires using the per-cluster credential rotation action.

The ClusterRole grants only `get` and `list` for namespaces, nodes, pods and deployments, plus `get` for `/version`. It does not grant create, update, patch, delete, exec, logs, secrets or workload mutation.

## API contract

All routes require an authenticated `tenant-admin` role and a validated `tenant_id` claim.

| Method | Route | Behavior |
|---|---|---|
| GET | `/api/kubernetes/clusters` | List the caller tenant's cluster connections |
| POST | `/api/kubernetes/clusters` | Register cluster and encrypt bearer token |
| POST | `/api/kubernetes/clusters/{id}/credentials` | Rotate encrypted bearer token |
| POST | `/api/kubernetes/clusters/{id}/connection-test` | Read `/version`, update connection status |
| GET | `/api/kubernetes/clusters/{id}/inventory` | Read namespaces, nodes, pods and deployments; persist snapshot |
| GET | `/api/kubernetes/clusters/{id}/snapshots` | List recent snapshot metadata and resource counts |
| POST | `/api/kubernetes/clusters/{id}/disable` | Disable this platform connection; does not alter the cluster |

Registration body:

```json
{
  "name": "development",
  "endpoint": "https://api.dev.example.internal:6443",
  "projectId": "00000000-0000-4000-8000-000000000000",
  "bearerToken": "<short-lived service-account token>"
}
```

Omit `projectId` for a tenant-level connection; when supplied, the project must be active and owned by the authenticated tenant. The product UI can select from the caller tenant's active projects.

The product UI calls the same-origin `/api/kubernetes/*` BFF. The BFF forwards the platform session cookie and allowlists only the documented cluster routes.

## Reproducible verification

- API unit tests use a deterministic HTTP handler to verify bearer authentication, version parsing, inventory normalization and endpoint allowlisting.
- API integration tests cover registration, credential redaction/rotation, tenant isolation, role enforcement and unallowlisted endpoint rejection.
- Playwright covers the user workflow using mocked API responses. This verifies UI/BFF interaction, not a live Kubernetes cluster.
- Apply migration `20261107180000_AddKubernetesManagement` through the existing reviewed migration process before starting the API.

No cluster is provisioned or modified by these tests. For an actual live demonstration, register a reachable cluster with the read-only RBAC identity and verify the connection status and inventory against that cluster.
- Cluster connections can be tenant-level or associated with an active project belonging to the authenticated tenant; cross-tenant or archived project IDs are rejected.
- Inventory snapshots are persisted with aggregate counts and capped at the latest 50 snapshots per cluster to bound storage growth.

## Local Kind demonstration setup

The repository includes a local-only Kind cluster configuration and bootstrap script:

```sh
bash scripts/kubernetes/create-kind-demo.sh
```

The script creates the cluster only if it does not already exist, applies the read-only RBAC manifest and prints a one-hour service-account token. It does not delete or modify an existing cluster.

The API endpoint is `https://127.0.0.1:6443`; configure:

```sh
export KUBERNETES__ALLOWEDHOSTS__0=127.0.0.1
```

Kind uses a cluster-local CA. Export it and add it to the trust store used by the API process; do not disable TLS verification:

```sh
kubectl --context kind-engineering-platform config view --raw --minify \
  -o jsonpath='{.clusters[0].cluster.certificate-authority-data}' \
  | base64 --decode > /tmp/engineering-platform-kind-ca.crt
```

On Linux, install the CA into the host trust store using the distribution's trusted-CA procedure (for Debian/Ubuntu, copy it into `/usr/local/share/ca-certificates/` and run `sudo update-ca-certificates`). On macOS, add it to the login keychain as a trusted root using `security add-trusted-cert`. Run the API on the host for this loopback endpoint, with its existing PostgreSQL and secret-vault configuration; a container's `127.0.0.1` is not the host loopback.

Then register `https://127.0.0.1:6443` in the product workspace and paste the one-hour token printed by the script. This is a local demonstration recipe only. It has not been executed in the current development environment; record the actual API/runtime version and successful live connection before marking the local demo verified.
