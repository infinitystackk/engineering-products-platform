# Docker and Kubernetes Products

This product family owns container and Kubernetes lifecycle tooling.

## Kubernetes Management — current implementation slice

The first operational slice is implemented in the platform API and User Portal:

- Tenant-admin cluster registration, listing, disable and credential rotation.
- Optional active-project association validated against the authenticated tenant.
- Encrypted service-account bearer tokens using the shared secret vault.
- Generic Kubernetes REST connectivity and read-only inventory for version, namespaces, nodes, pods and deployments.
- Persisted inventory snapshots with a latest-50-per-cluster retention limit.
- Tenant-scoped audit events and a read-only RBAC manifest.
- Local Kind demo configuration and onboarding instructions.

Implementation details and operator setup: [Kubernetes Management guide](../../docs/products/kubernetes/README.md).

## Explicit release boundary

This README and the console workspace do not constitute a published marketplace release. No product artifact, immutable release record or public catalogue listing is created by this slice. Package generation, security scanning, SBOM/provenance, release approval and marketplace publishing remain Product Factory acceptance work.

The adapter is generic Kubernetes REST. AKS/EKS/GKE-specific onboarding, kubeconfig/client-certificate authentication, private CA upload, pagination, backup/upgrade operations, workload mutation, Helm and Argo CD integration remain outstanding.

All current Kubernetes operations are read-only. Do not add manifest apply, exec, secret reads or destructive cluster actions without a separate authorization, approval and security review.
