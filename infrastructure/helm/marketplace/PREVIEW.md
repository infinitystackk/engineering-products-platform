# Isolated marketplace preview

The marketplace Helm chart keeps its default behavior. The isolated workflow uses a separate environment, a `marketplace-preview-*` namespace, and signed digests under ACR's `marketplace-preview/api` and `marketplace-preview/web` repositories. The workflow cannot provision infrastructure, build or publish images, or run database migrations.

## Readiness checklist

| Required item | Readiness |
| --- | --- |
| Dedicated namespace | Unverified. Supply the exact existing namespace in `PREVIEW_NAMESPACE`, authorize the deployment identity there, and annotate it `engineering-products.io/preview-binding-sha256` only after independently reviewing every binding. Never annotate `marketplace`. |
| Database | Unverified. Supply the exact dedicated database ARM ID in `PREVIEW_DATABASE_ID` and confirm the preview Key Vault's `api-postgres` connects only to it. Prepare and approve migration independently before deployment. Preflight reads only the database ARM resource metadata. It neither decrypts the connection string nor attests its contents. |
| Artifacts | Unverified. Supply `PREVIEW_ARTIFACT_ACCOUNT`, verify private `quarantine` and `published` containers and namespace workload identity permissions, and confirm none are production resources. |
| Identity / Key Vault | Unverified. Supply `PREVIEW_WORKLOAD_CLIENT_ID`, `PREVIEW_TENANT_ID`, and `PREVIEW_VAULT`. Verify the service-account federation and scoped secret access for preview `api-postgres` and `api-jwt-signing`. Configure preview-only GitHub OIDC using environment-scoped `CLIENT_ID`, `TENANT_ID`, and `SUBSCRIPTION_ID`. Keep the workload identity separate from the workflow identity. |
| DNS / TLS | Unverified. Provide separate preview API and web hostnames plus ingress class and a namespace-local TLS secret. Verify network routing and browser trust. |
| Images | No preview candidate verified. Build and publish separately with approval, then store exact API/web digests, ACR hostname, and the authorized signer public key. The preview workflow verifies signatures and checks deployed digests. It does not reuse the production repository paths. |
| Runner | The last GitHub check found no repository runner with the `azure-aks-private` label. Confirm a connection eligible for this repository with private cluster/API access and install Azure CLI, kubectl, kubelogin, Helm, Docker, and cosign. |
| Workflow | Code prepared, never executed. Protect the `marketplace-preview` environment with a main-only branch restriction and an approval policy appropriate to the preview. Do not use the production environment for these steps. |

Compute the binding by joining the exact values, one per line including a final newline, in this order, and applying SHA-256: AKS ARM ID, namespace, database ARM ID, registry hostname, workload client ID, tenant ID, vault name, artifact storage account, ingress class, web host, API host, TLS secret name. Set the digest as `PREVIEW_BINDING_SHA256` and the namespace annotation. This confirms the target with the namespace owner; it does not make a shared database or storage account safe.

## Manual sequence after authorization

On protected `main`, approve the exact merged commit in `PREVIEW_APPROVED_SHA`. Use **Azure AKS isolated marketplace preview** with the exact `confirm_namespace`.

1. `operation=preflight`, `schema_reviewed=false`. Expect read-only checks for the selected database ARM resource, namespace binding, signed image digests, and Helm rendering.
2. Separately review the dedicated preview schema and migration evidence. No migration operation exists in this workflow.
3. `operation=deploy`, `schema_reviewed=true`. Only after separate authorization and successful preflight. Expect an atomic Helm rollout in the already-existing namespace.
4. `operation=verify`, `schema_reviewed=false`. Expect both rollouts, deployed digests, and HTTPS endpoint checks. Complete publication and buyer acceptance against the approved hostname separately.

## Local publication acceptance

Use the private loopback package-preview database and web port marker documented in the solution package README. Set the API's upload, validation, and delivery paths to distinct directories inside that preview root. Register four independent test identities and allowlist only the intended roles (optionally also allowlist the seller for review to demonstrate the self-review guard). Store the four test logins in a private JSON file keyed by `seller`, `reviewer`, `publisher`, and `buyer`. Provide a fresh local ClamAV database via `CLAMAV_DATABASE` and a small documentation ZIP. Run `node apps/web/scripts/verify-publication-browser.mjs LOOPBACK_WEB_URL PREVIEW_ROOT TEST_ZIP PRIVATE_ACTORS_JSON`. The browser uses actual UI actions. The local evidence recorder updates scan metadata only. Approval, rejection, publication, purchase and download all use the application.
