# Azure private foundation stack

Use one independent backend key and resource group per environment. Copy the matching `foundation.tfvars.json.example` from `azure/environments/<environment>/`, replace the zero UUIDs and example names, and pass its explicit path as a variable file. Provision or approve the environment resource group and register the required Azure resource providers first. The resource group is a data lookup. Terraform never manages its lifecycle. The bootstrap state account and container must be separate from the data artifacts managed here.

The network module creates one VNet, NSGs and the selected subnets. The default outbound access is disabled. Supply customer firewall routes or explicitly opt in to the metered NAT feature by enabling it and selecting the subnets that need it. A route table is created only when a subnet requests one and contains no implicit routing overrides. The NSGs use default Azure rules. Review required subnet traffic and add explicit customer-specific rules before workloads are exposed or by policy overlay. Check VNet, peering, VPN, cluster service and pod ranges for overlap independently before deploying. Connect the runner to the private network where required.

The security module creates private Blob and Key Vault endpoints, Azure Private DNS links, a versioned artifact account, the private `published` and `quarantine` containers, Key Vault with purge protection, and Azure Monitor diagnostics to a capped Log Analytics workspace. Supply existing centrally managed DNS zone IDs to avoid duplicate zone creation. The customer owns any links to those existing zones and must grant scoped permission for the endpoint DNS zone group.

The user-assigned workload identity receives only Blob Data Reader on `published` by default. Set `workload_secret_names` to grant Key Vault Secrets User on the named scopes only. Populate values separately with an authorized identity. This stack creates no secret values, tenant-wide roles, or database users. Use the outputs to configure the AKS integration or other stacks through a reviewed interface. The deployment identity needs control-plane writes on the dedicated group and narrow permission to manage the exact role assignments. Do not grant subscription Owner.

AzureRM 4.60.0 and Terraform 1.11.4 are pinned. Review a saved plan before applying. Default private services and diagnostics can incur Azure charges. The module's default retention is longer in production. A daily log cap can hide operational telemetry when reached. Scale retention and quota only after reviewing projected cost, data residency requirements, and security policy.

The guarded deployment pipeline rejects deletions. Use a separately authorized decommission plan with reviewed ownership and an independent approval. Shared Azure resource groups, centrally managed DNS zones, and backend state resources are outside this stack. Never force-unlock active state. Review dependencies, backups and retention before any destructive operation. Key Vault remains recoverable during its soft deletion window and cannot be purged early. Treat this stack as validated against provider schema and mock plans until an isolated live Azure plan and deployment are authorized and recorded.

## Ownership and integration boundaries

| Resources | Owner and deployment responsibility |
| --- | --- |
| Subscription, environment resource group, backend storage, Entra OIDC and cloud policy | Customer administrator or the separately reviewed bootstrap workflow. This stack only resolves the supplied resource group. |
| VNet, subnets, NSGs, optional route table and optional NAT | Foundation state for the selected environment. Consumer stacks read explicitly approved subnet IDs. They must not create conflicting subnet or NSG associations. Route definitions in a customer overlay need separate review. |
| Artifact storage, private containers, Key Vault, private endpoints, created DNS zones and their links | Foundation state. Centrally managed DNS zones passed by ID remain customer-owned along with their links. Validate runner and workload private name resolution in each network after deployment. |
| Log Analytics workspace, daily cap and configured diagnostic settings | Foundation state. The quota caps metered ingestion, not Azure spending. Optional artifact availability alerts and their action group belong to this state. Customer monitoring owns private connectivity, ingestion quota, backup and application alerts. |
| Workload identity, published container reader, named secret scopes | Foundation state. Runtime authentication and any federated service-account binding are configured only in the authorized consumer stack. Dedicated publishers and operators require separately scoped roles. |
| AKS, ACR and application workloads | Separate consumer stacks. The foundation neither creates shared networking there nor grants registry permissions. |

Export `subnet_ids`, `virtual_network_id`, `artifact_container_ids`, `key_vault_id`, `log_analytics_workspace_id`, and `private_dns_zone_ids` from approved foundation state to the consumer stack's private configuration. Pass only the exact output needed by each consumer. Do not distribute state files. The NSGs do not authorize internet-originated inbound traffic by default. They still allow VNet traffic under Azure's default rules; implement customer-specific restrictions before treating workloads in the VNet as mutually isolated. Published artifacts remain private. This module does not grant writes, deletes or quarantine reads to its workload identity.

For operational verification, confirm both private endpoints are approved, the vault and artifact account remain public-network disabled, unauthenticated blob access is denied, provider diagnostics reach Log Analytics, and the workload identity can read only the intended published container and secrets. Run these checks from an authorized private customer runner. During incident recovery, compare the Terraform state lineage to the reviewed copy, inspect current resources non-destructively, and continue only with a fresh plan. Recover artifact bytes from approved storage versions and check their SHA-256. A quarantined release is not promoted as part of disaster recovery.

## Artifact storage alerts

Configure an operations mailbox for production or document the equivalent alert in your existing monitoring service. To use the module's notification, add this object to the selected foundation input file.

```json
"artifact_availability_alert": {
  "email": "ops@example.test",
  "minimum_availability": 99.9
}
```

Replace the example address with a customer-controlled operational mailbox. The email address is recorded in Terraform state. Review Azure Monitor charges and grant the deployment identity scoped control-plane permissions for metric alerts and action groups in the selected environment resource group. The rule evaluates average storage account Availability every five minutes over a fifteen-minute window. It does not grant storage access or change the storage firewall. [Azure Storage availability metric](https://learn.microsoft.com/en-us/azure/azure-monitor/reference/supported-metrics/microsoft-storage-storageaccounts-metrics)

In an authorized test environment, use Azure Monitor's **Test action group** to confirm inbox delivery. From a private runner, read a known disposable artifact with its authorized identity, confirm the digest and check that metric telemetry appears for the expected account. Record rule scope, threshold, time window and email delivery. An inactive or idle account can lack metric samples, so use a separate private endpoint probe to detect DNS, network or authentication failures. Keep live notification and metric testing evidence separate from Terraform's mocked configuration tests.
