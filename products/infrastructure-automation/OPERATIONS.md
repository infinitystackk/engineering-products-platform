# Deployment and operations

## Ownership and separation

| Boundary | Ownership |
| --- | --- |
| Azure subscription, tenant and existing resource groups | Customer administrator. Stacks must receive explicit IDs, regions and resource-group names. |
| Bootstrap state and resources | Separate administrator ownership. Bootstrap inputs must explicitly identify the approved state account, networking and CI identity targets. Keep the pre-backend bootstrap state restricted and backed up. |
| Foundation | One distinct state key per environment. Publish only approved VNet, subnet, vault, storage and observability IDs for dependent roots. |
| Workload stacks | Distinct keys per environment and stack. Each consumes only reviewed dependency IDs. Review all provider changes and role assignments before executing. |

For foundation, fill the matching environment examples and review the private endpoint and DNS inputs. For the integrated foundation and AKS deployment, set `existing_node_subnet_id` to the reviewed foundation AKS subnet output. Without this input the container stack creates a separate network, which does not automatically reach foundation resources. Pass the approved registry and vault references and verify the selected private DNS zones are linked to each consuming VNet. For PostgreSQL, supply the foundation's delegated subnet and a customer-owned linked zone that ends in `.postgres.database.azure.com`. `private_registry` provisions a paid Premium ACR only when explicitly configured. Validate node and service address ranges with the container stack's network check. A private API requires a runner with network routing and private DNS. Assign cluster and namespace roles separately with Azure RBAC. Cluster probing, CSI mounts and image pulls are live acceptance items.

Application platform requires an App Service delegated integration subnet, a private endpoint subnet, a linked `privatelink.azurewebsites.net` zone, and the exact approved Key Vault secret scope and URI. A private runner verifies both site and SCM DNS and uses Entra-based deployment. Obtain explicit approval for the paid App Service plan first. [Azure App Service private endpoint guidance](https://learn.microsoft.com/en-us/azure/app-service/networking/private-endpoint)

## Promote and verify

Use feature branches and protected pull requests. Run infrastructure checks without cloud credentials on untrusted changes. Bind each plan to its exact commit, environment and state backend. Use distinct preflight and apply identities with exact federated subjects, private artifact access, and environment approval. In Azure DevOps, configure equivalent protected service connections and environment approvals. Install only the product pipelines from `azure/pipelines`. Run a fresh plan for every target environment and reject unapproved changes, deletes or replacements. Verify application endpoints, data-plane identity access, backup settings and operational alerts after any authorized apply.

## State, recovery and teardown

Keep backend data private with Entra authentication, versioning, network restrictions and a separate access role. Retain the reviewed change record and the exact plan digest. If a runner loses a lock, identify the lock owner and verify competing writers are stopped before an administrator considers lock-specific recovery. Back up state privately and verify its bytes first. Never restore stale state to roll back an application release. Use the last approved application digest and review any infrastructure reversal as a new plan. Do not apply import or destroy plans through the standard deployment pipeline. For decommissioning, obtain separate authorization, inventory shared dependencies and review a dedicated destroy plan. Preserve the backend, recovery snapshot and shared resource groups unless separately authorized.

## Service scope and cost

Only the included roots are implemented. Service coverage is not a certification or a complete enterprise landing zone. Function Apps, Container Apps, API Management, Logic Apps, Event Grid, MySQL, Redis, Data Factory, Synapse, Azure ML, Application Gateway, Front Door, Firewall and Bastion are outside this release unless explicitly listed in a validated root. Do not plan capacity or purchase the bundle based on absent integrations. AKS nodes, private endpoints, Premium ACR, App Service and managed data/messaging tiers can incur ongoing charges. Review SKU, retention and downstream costs before planning. Hosted runs and customer cloud verification remain open.

The two private-endpoint-only storage accounts have narrow Trivy AZU-0010 exceptions for the trusted Microsoft-services firewall bypass. Access remains denied by default, public network access and Shared Key remain disabled, and mocked tests assert that the bypass stays disabled. Other high and critical findings still block validation.

## Isolated customer acceptance before production

Keep a restricted evidence record with the package SHA-256, configuration commit, environment, reviewed plan receipt, runner identity, Azure resource IDs, UTC test times, and pass or fail for each row. Keep state, tokens, secrets, and raw plans out of release notes. Repeat the applicable pipeline checks for each CI system advertised as supported.

| Gate | Required observed result |
| --- | --- |
| Bootstrap and federation | On a private runner, both phase identities authenticate to the expected tenant and subscription. Verify the plan identity is read-only for workload resources, both identities can access only their state container, and no other environment grants access. Record private Blob DNS resolution, versioning and soft-delete settings. |
| State concurrency and recovery | In disposable state, observe the Terraform lease and contention failure between writers. Record an ETag and version before testing separately authorized recovery to an isolated location. Verify the restored bytes by SHA-256. Preserve the original. |
| Plan and apply | Start with the protected dev foundation plan and review the saved plan and exact receipt privately. With separate authorization apply that exact plan. Verify the post-apply normal plan converges. For drift, use independently authorized disposable infrastructure and confirm an unexpected difference blocks the guarded path. |
| Network and runtime | Resolve and reach private endpoints from approved networks and confirm public access is denied. Verify the intended workload identity can access only authorized Blob and Key Vault data. For AKS, verify private API access, a healthy node pool, a pull from the approved registry, and a Key Vault CSI mount. For App Service, verify private site and SCM DNS and the authorized health endpoint. |
| Database and backups | Connect privately with TLS as the intended Entra application role. Verify access to a permitted object and denial of unrelated access. Confirm retention and exercise an approved point-in-time restore to a separately named target. Record the recovered timestamp and validate known data with the DBA. |
| Monitoring and upgrades | Confirm diagnostics arrive in Log Analytics and a controlled alert is delivered to the intended recipient. Verify in-cluster health, free node capacity, and disruption budget before reviewing an AKS upgrade in dev. Document application rollback by approved image digest separately from infrastructure recovery. |
| Release | Approve the exact ZIP and its manifest, marketplace listing and buyer-download SHA-256. Keep simulated checkout separate from commercial payment activation. Obtain owner approval before public publication or actual sales. |

If a gate cannot run, record the exact approval, private connectivity, permission, capacity, or configuration it needs. A successfully rendered plan or a mock suite does not satisfy a runtime gate.
