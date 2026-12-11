variable "aks_node_cidr" {
  type        = string
  description = "Reviewed free CIDR within the existing marketplace VNet."
  default     = null
  validation {
    condition     = var.aks_node_cidr == null || can(cidrnetmask(var.aks_node_cidr))
    error_message = "Set a valid IPv4 subnet CIDR."
  }
}

variable "aks_service_cidr" {
  type        = string
  description = "Reviewed Kubernetes service range outside the VNet, pod range, and connected networks."
  default     = null
  validation {
    condition     = var.aks_service_cidr == null || can(cidrhost(var.aks_service_cidr, 10))
    error_message = "Set an IPv4 service CIDR with room for the DNS service."
  }
}

variable "aks_pod_cidr" {
  type        = string
  description = "Reviewed Azure CNI overlay pod range outside the VNet, service range, and connected networks."
  default     = null
  validation {
    condition     = var.aks_pod_cidr == null || can(cidrnetmask(var.aks_pod_cidr))
    error_message = "Set a valid IPv4 pod CIDR."
  }
}

variable "aks_node_vm_size" {
  type        = string
  description = "Reviewed Central India AKS-supported VM size."
  default     = "Standard_D4s_v5"
}

resource "azurerm_subnet" "aks" {
  name                 = "aks"
  resource_group_name  = local.group.name
  virtual_network_name = azurerm_virtual_network.marketplace.name
  address_prefixes     = [var.aks_node_cidr]
}

resource "azurerm_user_assigned_identity" "aks_control_plane" {
  name                = "${local.prefix}-aks-control"
  resource_group_name = local.group.name
  location            = var.location
  tags                = var.tags
}

resource "azurerm_role_assignment" "aks_network" {
  scope                = azurerm_subnet.aks.id
  role_definition_name = "Network Contributor"
  principal_id         = azurerm_user_assigned_identity.aks_control_plane.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_kubernetes_cluster" "marketplace" {
  name                              = "${local.prefix}-aks"
  resource_group_name               = local.group.name
  location                          = var.location
  dns_prefix                        = "${local.prefix}-aks"
  sku_tier                          = "Standard"
  oidc_issuer_enabled               = true
  workload_identity_enabled         = true
  local_account_disabled            = true
  role_based_access_control_enabled = true
  private_cluster_enabled           = true
  tags                              = var.tags

  azure_active_directory_role_based_access_control {
    azure_rbac_enabled = true
    tenant_id          = data.azurerm_client_config.current.tenant_id
  }

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.aks_control_plane.id]
  }

  default_node_pool {
    name                        = "system"
    vm_size                     = var.aks_node_vm_size
    vnet_subnet_id              = azurerm_subnet.aks.id
    auto_scaling_enabled        = true
    min_count                   = 2
    max_pods                    = 30
    max_count                   = 3
    temporary_name_for_rotation = "systemtmp"
  }

  network_profile {
    network_plugin      = "azure"
    network_plugin_mode = "overlay"
    network_policy      = "cilium"
    network_data_plane  = "cilium"
    load_balancer_sku   = "standard"
    service_cidr        = var.aks_service_cidr
    dns_service_ip      = try(cidrhost(var.aks_service_cidr, 10), null)
    pod_cidr            = var.aks_pod_cidr
  }

  oms_agent {
    log_analytics_workspace_id      = azurerm_log_analytics_workspace.marketplace.id
    msi_auth_for_monitoring_enabled = true
  }

  key_vault_secrets_provider {
    secret_rotation_enabled = true
  }

  depends_on = [azurerm_role_assignment.aks_network]

  lifecycle {
    prevent_destroy = true
    precondition {
      condition     = alltrue([for cidr in [var.aks_node_cidr, var.aks_service_cidr, var.aks_pod_cidr] : cidr != null])
      error_message = "Provide reviewed AKS node, service and pod ranges."
    }
  }
}

# Keep the application endpoint stable across ingress controller upgrades.
# The IP is in the existing deployment resource group so the Terraform OIDC
# principal can manage it. AKS receives Network Contributor only on this IP.
resource "azurerm_public_ip" "aks_ingress" {
  name                = "${local.prefix}-ingress-pip"
  resource_group_name = local.group.name
  location            = azurerm_kubernetes_cluster.marketplace.location
  allocation_method   = "Static"
  sku                 = "Standard"
  ip_version          = "IPv4"
  tags                = var.tags

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_role_assignment" "aks_ingress_ip" {
  scope                            = azurerm_public_ip.aks_ingress.id
  role_definition_name             = "Network Contributor"
  principal_id                     = azurerm_user_assigned_identity.aks_control_plane.principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

output "aks_ingress_public_ip" {
  description = "Stable public IPv4 address for the application ingress only."
  value       = azurerm_public_ip.aks_ingress.ip_address
}

output "aks_ingress_public_ip_name" {
  description = "Public IP resource name attached to the AKS ingress Service."
  value       = azurerm_public_ip.aks_ingress.name
}

resource "azurerm_role_assignment" "aks_registry_pull" {
  scope                = azurerm_container_registry.marketplace.id
  role_definition_name = "Container Registry Repository Reader"
  principal_id         = azurerm_kubernetes_cluster.marketplace.kubelet_identity[0].object_id
  principal_type       = "ServicePrincipal"
  condition_version    = "2.0"
  condition            = <<-CONDITION
    (
      (
        !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/content/read'})
        AND !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/metadata/read'})
      )
      OR @Request[Microsoft.ContainerRegistry/registries/repositories:name] StringEqualsIgnoreCase 'marketplace/api'
      OR @Request[Microsoft.ContainerRegistry/registries/repositories:name] StringEqualsIgnoreCase 'marketplace/web'
    )
  CONDITION
}

resource "azurerm_federated_identity_credential" "aks_workload" {
  for_each            = toset(["api", "migration"])
  name                = "marketplace-aks-${each.key}"
  resource_group_name = local.group.name
  parent_id           = azurerm_user_assigned_identity.workload[each.key].id
  issuer              = azurerm_kubernetes_cluster.marketplace.oidc_issuer_url
  subject             = "system:serviceaccount:marketplace:marketplace-${each.key}"
  audience            = ["api://AzureADTokenExchange"]
}
