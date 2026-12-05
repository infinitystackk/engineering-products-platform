# Azure Kubernetes Service landing zone

Use this kit to establish a new AKS cluster in a designated resource group. Terraform owns the cluster, VNet and node subnet, subnet NSG attachment, the two managed identities, and the three scoped role assignments. An administrator supplies the resource group, RBAC-enabled Key Vault secret, classic registry with registry-level RBAC, and optional Log Analytics workspace. The module does not read the secret value. Use a separate integration for an ABAC-enabled registry, which has different pull roles.

Azure CNI Overlay separates workload and node addresses. The default subnet NSG uses Azure default rules and does not enforce egress isolation. Integrate a reviewed firewall or network policy before use in a restricted network. A private API is mandatory in production. Development, test and staging can opt into a public API with authorized source ranges. Private operators need network routing and private DNS to the API. The workload identity federates exactly one Kubernetes service account, and its secrets role is scoped to one existing secret. Cluster operator access is delegated separately through Azure Kubernetes Service RBAC roles at the intended cluster or namespace. Static Kubernetes credentials are disabled.

## Configure and validate

Copy the environment profile into a private working directory and replace placeholder names and scopes. Confirm cluster version, regional SKU capacity, Azure provider registration, network ranges, quotas, and target budgets. Supply the connected network CIDRs as a JSON list when validating a profile. Example commands from the packaged AKS directory with Terraform 1.11 and Python 3.10+.

```sh
python3 check-network.py environments/production.tfvars.json --connected connected.json
terraform fmt -check -recursive
terraform init -backend=false -lockfile=readonly
terraform validate
```

The example profiles contain no credentials. Keep a dedicated AzureRM backend per environment, with an existing protected blob container, a distinct state key, Entra/OIDC authentication, private network access, and storage data permissions only for the designated state identity. Validate blob versioning and recovery separately. Add the backend block in the customer's deployment root before initialization. Do not initialize a production root against a local state file as a substitute for remote state. Run plan and apply from the same initialized root and Terraform version.

## Plan, deploy, and operate

Authenticate normal CI through Entra federation from the protected deployment environment. Require restricted plan artifacts, plan SHA-256 review, and separate apply approval on the exact commit and saved plan. Keep backend access, resource provisioning, and delegation scoped separately. The plan runner needs resource reads and the backend’s required blob lease/read permissions. The apply identity additionally needs scoped write access and role assignment delegation covering the subnet, registry, and secret grants. Use an approved identity with those rights or pre-create narrowly scoped grants through the organization’s IAM process.

Use separate stages for backend setup, plan, approval, apply, workload release and smoke checks. A typical plan is `terraform plan -var-file=environments/production.tfvars.json -out=approved.tfplan`. Keep the plan private. Use the package's saved plan review entrypoint with the approved SHA-256 and action limits. Only after review and state freshness verification should an authorized operator use `terraform apply approved.tfplan`. Neither the module nor the package runs apply. Never blindly force-unlock. Preserve the lock owner evidence and a verified state backup, confirm the writer is stopped, then follow the backend recovery procedure.

After provisioning, grant the deployment runner private DNS and routing. Install a workload chart from pinned sources and create a service account matching the configured namespace/name with the workload client ID annotation. Apply the workload identity pod label. Configure the Key Vault CSI SecretProviderClass for the existing vault and secret, mounted as a file. Pull the approved image by digest. Review nodes, rollout, probe, metrics and service readiness before promotion. Roll back a workload via a separately reviewed chart revision and digest. Infrastructure rollback should use reviewed Terraform changes; restoring old state bytes is disaster recovery, not a workload rollback.

Protect main with required checks. Use feature branches and pull requests, tag reviewed release commits, and use protected deployment environments for staged promotion. Branch hotfix work from the released revision, obtain the same checks, then merge the fix back into main.

Use explicit destructive approval and a reviewed destroy plan only for a dedicated, verified cluster. Rotate credentials and access grants before removing a decommissioned deployment. Preserve shared ACR, vault, workspace and state backend.

## Acceptance scope

Provider 4.60.0 is pinned. Local validation covers provider schema and profile network checks. Azure resource creation, private connectivity, CSI retrieval, cloud scans, cluster deployment and hosted CI acceptance require a customer-owned environment. The sample Helm charts are a separate product. This module is Azure-specific.

The `ci/` examples are validation-only. For GitHub, copy the example to `.github/workflows/` in the extracted kit repository. In Azure DevOps, select the YAML and attach it as a required branch build validation policy. The Azure example expects a dedicated agent pool with Terraform 1.11.4 and Python 3.10+ preinstalled. Neither needs cloud credentials. Configure authenticated plan and deployment stages separately after choosing the customer's protected environments and backend.
