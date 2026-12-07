# Azure Infrastructure Automation · 1.0.0 candidate

A single Azure solution bundle with isolated Dev, Test, Staging and Production configurations. The marketplace delivers one ZIP. Cloud selection is Azure; the environments and optional stacks are chosen only in the customer's deployment configuration.

## Included implementation

- **Foundation** owns the environment network, NSGs, optional routes and NAT, private artifact storage and Key Vault, private DNS, a scoped workload identity and central logs.
- **Container platform** deploys AKS with Azure RBAC, OIDC/workload identity, autoscaling and Key Vault CSI. It can reuse the foundation node subnet and an existing ACR or create an explicitly enabled private Premium ACR.
- **Application platform** deploys an opt-in private Linux App Service with a separate integration subnet and one scoped Key Vault secret grant.
- Additional opt-in **data and integration stacks** are documented alongside their own inputs. These use separate state keys and depend on reviewed foundation outputs.
- Bootstrap prepares environment-specific remote state and configurable exact-subject federated identities. GitHub Actions and Azure DevOps definitions are examples to install in the customer repository.

The download is a candidate, with local package and Terraform checks. A customer-owned Azure sandbox is required to validate remote state, federation, provider operations, network reachability and hosted pipeline controls. Review [OPERATIONS.md](OPERATIONS.md) for ownership, constraints, deployment and recovery.

## Quick start

1. Verify the download SHA-256 against the reviewed listing or distribution manifest. Extract the ZIP, then run `python3 tests/verify-package.py`.
2. Use Terraform 1.11.4, Python 3.11+, Azure CLI and the tools required by the selected CI workflow. Review the AzureRM 4.60.0 lock files. Use a private customer repository and a private runner with access to the backend.
3. Select the environment inside the ZIP. Copy example values to the backend and Terraform inputs expected by the automation. Replace every placeholder privately. Verify Azure SKU availability, service registrations, network allocation and spending limits independently.
4. Read the bootstrap and pipeline guides before enabling authenticated jobs. Use isolated credentials and review the exact plan before authorizing any apply.
5. Deploy foundation first. Pass reviewed output IDs to the opted-in workload stacks. Check service health and permissions before promoting application workloads.

There is no production state, service credential, public demo configuration or payment integration in this archive.
