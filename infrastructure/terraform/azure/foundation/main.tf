locals {
  group    = data.azurerm_resource_group.deployment
  prefix   = var.name_prefix
  identity = { for name, identity in azurerm_user_assigned_identity.workload : name => identity.principal_id }
}

resource "azurerm_virtual_network" "marketplace" {
  tags                = var.tags
  name                = "${local.prefix}-vnet"
  location            = var.location
  resource_group_name = local.group.name
  address_space       = [var.network_cidr]
}

resource "azurerm_subnet" "workload" {
  for_each = {
    apps     = { cidr = var.apps_cidr, service = "Microsoft.App/environments" }
    database = { cidr = var.database_cidr, service = "Microsoft.DBforPostgreSQL/flexibleServers" }
  }
  name                 = each.key
  resource_group_name  = local.group.name
  virtual_network_name = azurerm_virtual_network.marketplace.name
  address_prefixes     = [each.value.cidr]
  service_endpoints    = each.key == "database" ? ["Microsoft.Storage"] : []

  delegation {
    name = each.key
    service_delegation {
      name    = each.value.service
      actions = ["Microsoft.Network/virtualNetworks/subnets/join/action"]
    }
  }
}

resource "azurerm_private_dns_zone" "postgres" {
  name                = "${local.prefix}.postgres.database.azure.com"
  resource_group_name = local.group.name
}

resource "azurerm_private_dns_zone_virtual_network_link" "postgres" {
  name                  = "marketplace"
  resource_group_name   = local.group.name
  private_dns_zone_name = azurerm_private_dns_zone.postgres.name
  virtual_network_id    = azurerm_virtual_network.marketplace.id
}

resource "azurerm_postgresql_flexible_server" "marketplace" {
  tags                              = var.tags
  name                              = "${local.prefix}-pg"
  resource_group_name               = local.group.name
  location                          = var.location
  version                           = "16"
  sku_name                          = var.database_sku
  storage_mb                        = 32768
  backup_retention_days             = 14
  administrator_login               = var.database_admin_login
  administrator_password_wo         = var.database_admin_password
  administrator_password_wo_version = var.database_password_version
  public_network_access_enabled     = false
  delegated_subnet_id               = azurerm_subnet.workload["database"].id
  private_dns_zone_id               = azurerm_private_dns_zone.postgres.id

  authentication {
    active_directory_auth_enabled = false
    password_auth_enabled         = true
  }

  depends_on = [azurerm_private_dns_zone_virtual_network_link.postgres, module.subnet_security]
  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_postgresql_flexible_server_database" "marketplace" {
  name      = "marketplace"
  server_id = azurerm_postgresql_flexible_server.marketplace.id

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_log_analytics_workspace" "marketplace" {
  tags                = var.tags
  name                = "${local.prefix}-logs"
  resource_group_name = local.group.name
  location            = var.location
  sku                 = "PerGB2018"
  retention_in_days   = 30
}

resource "azurerm_container_app_environment" "marketplace" {
  tags                       = var.tags
  name                       = "${local.prefix}-apps"
  resource_group_name        = local.group.name
  location                   = var.location
  infrastructure_subnet_id   = azurerm_subnet.workload["apps"].id
  log_analytics_workspace_id = azurerm_log_analytics_workspace.marketplace.id

  depends_on = [module.subnet_security]

  workload_profile {
    name                  = "Consumption"
    workload_profile_type = "Consumption"
  }
}

resource "azurerm_container_registry" "marketplace" {
  tags                   = var.tags
  name                   = "${local.prefix}acr"
  resource_group_name    = local.group.name
  location               = var.location
  sku                    = "Basic"
  admin_enabled          = false
  anonymous_pull_enabled = false
  role_assignment_mode   = "AbacRepositoryPermissions"
}

resource "azurerm_storage_account" "artifacts" {
  tags                            = var.tags
  name                            = "${local.prefix}artifacts"
  resource_group_name             = local.group.name
  location                        = var.location
  account_tier                    = "Standard"
  account_replication_type        = "ZRS"
  min_tls_version                 = "TLS1_2"
  https_traffic_only_enabled      = true
  shared_access_key_enabled       = false
  default_to_oauth_authentication = true
  allow_nested_items_to_be_public = false
  public_network_access_enabled   = false

  blob_properties {
    versioning_enabled = true
    delete_retention_policy {
      days = 30
    }
    container_delete_retention_policy {
      days = 30
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_storage_container" "artifacts" {
  for_each              = toset(["quarantine", "published"])
  name                  = each.key
  storage_account_id    = azurerm_storage_account.artifacts.id
  container_access_type = "private"

  lifecycle {
    prevent_destroy = true
  }
}

data "azurerm_client_config" "current" {}

resource "azurerm_key_vault" "marketplace" {
  tags                          = var.tags
  for_each                      = toset(["api", "migration"])
  name                          = "${local.prefix}-${each.key}-kv"
  resource_group_name           = local.group.name
  location                      = var.location
  tenant_id                     = data.azurerm_client_config.current.tenant_id
  sku_name                      = "standard"
  rbac_authorization_enabled    = true
  public_network_access_enabled = false
  purge_protection_enabled      = true

  network_acls {
    bypass         = "None"
    default_action = "Deny"
  }
  soft_delete_retention_days = 30

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_user_assigned_identity" "workload" {
  tags                = var.tags
  for_each            = toset(["web", "api", "worker", "migration", "publisher"])
  name                = "${local.prefix}-${each.key}"
  resource_group_name = local.group.name
  location            = var.location
}

resource "azurerm_role_assignment" "registry_pull" {
  for_each = {
    api       = "marketplace/api"
    migration = "marketplace/api"
    web       = "marketplace/web"
  }
  scope                            = azurerm_container_registry.marketplace.id
  role_definition_name             = "Container Registry Repository Reader"
  principal_id                     = local.identity[each.key]
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
  condition_version                = "2.0"
  condition                        = <<-CONDITION
    (
      (
        !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/content/read'})
        AND !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/metadata/read'})
      )
      OR @Request[Microsoft.ContainerRegistry/registries/repositories:name] StringEqualsIgnoreCase '${each.value}'
    )
  CONDITION
}

resource "azurerm_role_assignment" "registry_push" {
  scope                = azurerm_container_registry.marketplace.id
  role_definition_name = "Container Registry Repository Writer"
  principal_id         = var.deployment_principal_id
  principal_type       = "ServicePrincipal"
  condition_version    = "2.0"
  condition            = <<-CONDITION
    (
      (
        !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/content/read'})
        AND !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/metadata/read'})
        AND !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/content/write'})
        AND !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/metadata/write'})
      )
      OR @Request[Microsoft.ContainerRegistry/registries/repositories:name] StringEqualsIgnoreCase 'marketplace/api'
      OR @Request[Microsoft.ContainerRegistry/registries/repositories:name] StringEqualsIgnoreCase 'marketplace/web'
    )
  CONDITION
}

resource "azurerm_role_assignment" "runtime_secrets" {
  for_each                         = azurerm_key_vault.marketplace
  scope                            = each.value.id
  role_definition_name             = "Key Vault Secrets User"
  principal_id                     = local.identity[each.key]
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_role_assignment" "publisher_quarantine" {
  scope                            = azurerm_storage_container.artifacts["quarantine"].id
  role_definition_name             = "Storage Blob Data Reader"
  principal_id                     = local.identity["publisher"]
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_role_assignment" "publisher_published" {
  scope                            = azurerm_storage_container.artifacts["published"].id
  role_definition_name             = "Storage Blob Data Contributor"
  principal_id                     = local.identity["publisher"]
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_role_assignment" "api_published" {
  scope                            = azurerm_storage_container.artifacts["published"].id
  role_definition_name             = "Storage Blob Data Reader"
  principal_id                     = local.identity["api"]
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_monitor_action_group" "operators" {
  tags                = var.tags
  name                = "${local.prefix}-operators"
  resource_group_name = local.group.name
  short_name          = "marketplace"

  email_receiver {
    name          = "operations"
    email_address = var.alert_email
  }
}

resource "azurerm_monitor_metric_alert" "database_cpu" {
  tags                = var.tags
  name                = "${local.prefix}-database-cpu"
  resource_group_name = local.group.name
  scopes              = [azurerm_postgresql_flexible_server.marketplace.id]
  severity            = 2
  frequency           = "PT5M"
  window_size         = "PT15M"

  criteria {
    metric_namespace = "Microsoft.DBforPostgreSQL/flexibleServers"
    metric_name      = "cpu_percent"
    aggregation      = "Average"
    operator         = "GreaterThan"
    threshold        = 85
  }

  action {
    action_group_id = azurerm_monitor_action_group.operators.id
  }
}

output "database_fqdn" {
  value = azurerm_postgresql_flexible_server.marketplace.fqdn
}
