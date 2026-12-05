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

For a gated customer executor, use `ci/review-apply.sh --execute-reviewed-plan /private/path/approved.tfplan APPROVED_SHA256` from the initialized AKS directory. Set `APPROVED_COMMIT` to the reviewed checkout SHA and run with Terraform 1.11.4 and Python 3.10+ on PATH. The wrapper verifies a private copy of the exact plan and rejects destructive actions, drift, incomplete plans and imports before it invokes Terraform. Terraform performs its own stale-plan checks against the locked backend. This wrapper is an execution command and must be called only from the separately approved apply stage. CI PR validation must never call it.

### Protected GitHub Actions and Azure DevOps plan/apply

These templates are designed for a private customer project. Saved plans can contain sensitive values. Confirm repository and pipeline artifact access and retention before enabling either plan pipeline. Use isolated runners with routing to the backend and Azure endpoints. GitHub uploads the approved plan for one day. Configure Azure DevOps artifact access and retention separately.

Copy `ci/remote-backend.tf.example` to `backend.tf` and commit that credential-free backend declaration in the AKS directory of the downstream repository. Keep the backend HCL outside source control. Supply the existing storage account, resource group, container and distinct blob key using the environment-scoped `AKS_BACKEND_HCL` value. Set `AKS_CONNECTED_CIDRS` to the reviewed JSON CIDR inventory and customize and commit the selected placeholder profile before planning.

For GitHub, install `github-plan.yml` and `github-apply.yml` under `.github/workflows`. Create separate environment-bound federations and configure `CLIENT_ID`, `TENANT_ID`, and `SUBSCRIPTION_ID` per environment. Restrict environments to protected main and configure independent reviewers on apply. Run plan with the intended target. Obtain and review its exact fingerprint in the plan job and use the successful plan run ID and reviewed fingerprint as manual Apply inputs. Apply intentionally rejects artifacts from an older source commit.

For Azure DevOps, register `azure-plan.yml` as the pipeline named `AKS reviewed plan`. Register `azure-apply.yml` separately. Use federated service connections `aks-plan-ENV` and `aks-apply-ENV` and matching Azure DevOps environments. Configure branch control, approvals and exclusive locks outside YAML on apply. Manually select the specific reviewed pipeline run as the pipeline resource when queueing Apply. Enter its approved SHA-256 and ensure checkout and plan commit match. Each backend must use its own protected variable group and least-privilege bindings.

These templates and shell guards have local syntax and rejection-path acceptance only. Neither hosted workflow nor live Azure provisioning has been executed.
