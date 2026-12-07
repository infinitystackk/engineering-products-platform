terraform {
  required_version = ">= 1.11, < 2.0"
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "4.60.0"
    }
  }
}

provider "azurerm" {
  features {}
  resource_provider_registrations = "none"
}

data "azurerm_client_config" "current" {}
data "azurerm_resource_group" "target" {
  name = var.resource_group
}

locals {
  base = "${var.prefix}-${var.environment}"
  tags = merge(var.tags, { environment = var.environment, managed_by = "terraform" })
}

module "network" {
  source              = "./modules/network"
  name                = local.base
  resource_group_name = data.azurerm_resource_group.target.name
  location            = var.location
  vnet_cidr           = var.vnet_cidr
  node_cidr           = var.node_cidr
  tags                = local.tags
}

resource "azurerm_user_assigned_identity" "control" {
  name                = "${local.base}-control"
  resource_group_name = data.azurerm_resource_group.target.name
  location            = var.location
  tags                = local.tags
}

resource "azurerm_role_assignment" "subnet" {
  scope                = module.network.subnet_id
  role_definition_name = "Network Contributor"
  principal_id         = azurerm_user_assigned_identity.control.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_kubernetes_cluster" "cluster" {
  name                              = local.base
  dns_prefix                        = local.base
  location                          = var.location
  resource_group_name               = data.azurerm_resource_group.target.name
  private_cluster_enabled           = var.private_cluster
  local_account_disabled            = true
  oidc_issuer_enabled               = true
  workload_identity_enabled         = true
  role_based_access_control_enabled = true
  sku_tier                          = var.environment == "production" ? "Standard" : "Free"
  azure_policy_enabled              = true
  tags                              = local.tags

  azure_active_directory_role_based_access_control {
    azure_rbac_enabled = true
    tenant_id          = data.azurerm_client_config.current.tenant_id
  }

  dynamic "api_server_access_profile" {
    for_each = var.private_cluster ? [] : [1]
    content {
      authorized_ip_ranges = var.api_authorized_cidrs
    }
  }

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.control.id]
  }

  default_node_pool {
    name                        = "system"
    vm_size                     = var.node_sku
    vnet_subnet_id              = module.network.subnet_id
    auto_scaling_enabled        = true
    min_count                   = var.min_nodes
    max_count                   = var.max_nodes
    os_disk_size_gb             = 64
    temporary_name_for_rotation = "systemrotate"
  }

  network_profile {
    network_plugin      = "azure"
    network_plugin_mode = "overlay"
    network_policy      = "cilium"
    network_data_plane  = "cilium"
    pod_cidr            = var.pod_cidr
    service_cidr        = var.service_cidr
    dns_service_ip      = cidrhost(var.service_cidr, 10)
  }

  key_vault_secrets_provider {
    secret_rotation_enabled = true
  }

  dynamic "oms_agent" {
    for_each = var.log_analytics_workspace_id == null ? [] : [var.log_analytics_workspace_id]
    content {
      log_analytics_workspace_id      = oms_agent.value
      msi_auth_for_monitoring_enabled = true
    }
  }

  lifecycle {
    precondition {
      condition     = var.private_cluster || (length(var.api_authorized_cidrs) > 0 && !contains(var.api_authorized_cidrs, "0.0.0.0/0"))
      error_message = "Public API access requires explicit restricted operator CIDRs."
    }
    precondition {
      condition     = var.min_nodes <= var.max_nodes && (var.environment != "production" || (var.private_cluster && var.min_nodes >= 3))
      error_message = "Production requires a private API and at least three system nodes. Maximum cannot be below minimum."
    }
  }

  depends_on = [azurerm_role_assignment.subnet]
}

data "azurerm_container_registry" "registry" {
  name                = var.registry_name
  resource_group_name = var.registry_resource_group
}

resource "azurerm_role_assignment" "image_pull" {
  scope                = data.azurerm_container_registry.registry.id
  role_definition_name = "AcrPull"
  principal_id         = azurerm_kubernetes_cluster.cluster.kubelet_identity[0].object_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_user_assigned_identity" "workload" {
  name                = "${local.base}-workload"
  resource_group_name = data.azurerm_resource_group.target.name
  location            = var.location
  tags                = local.tags
}

resource "azurerm_federated_identity_credential" "workload" {
  name                = "marketplace-workload"
  resource_group_name = data.azurerm_resource_group.target.name
  parent_id           = azurerm_user_assigned_identity.workload.id
  issuer              = azurerm_kubernetes_cluster.cluster.oidc_issuer_url
  audience            = ["api://AzureADTokenExchange"]
  subject             = "system:serviceaccount:${var.workload_namespace}:${var.workload_service_account}"
}

resource "azurerm_role_assignment" "secrets" {
  scope                = var.vault_secret_scope
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_user_assigned_identity.workload.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_kubernetes_cluster_node_pool" "workloads" {
  for_each              = var.workload_pool == null ? {} : { workloads = var.workload_pool }
  name                  = "workload"
  kubernetes_cluster_id = azurerm_kubernetes_cluster.cluster.id
  vm_size               = each.value.vm_size
  vnet_subnet_id        = module.network.subnet_id
  mode                  = "User"
  auto_scaling_enabled  = true
  min_count             = each.value.min_nodes
  max_count             = each.value.max_nodes
  node_labels           = { workload = "applications" }
  tags                  = local.tags
  lifecycle {
    precondition {
      condition     = each.value.min_nodes >= 1 && each.value.max_nodes >= each.value.min_nodes
      error_message = "The workload pool requires a positive minimum no greater than the maximum."
    }
  }
}
