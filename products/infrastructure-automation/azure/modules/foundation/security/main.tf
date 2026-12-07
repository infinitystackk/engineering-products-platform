terraform {
  required_providers {
    azurerm = {
      source = "hashicorp/azurerm"
    }
  }
}

variable "name" { type = string }
variable "location" { type = string }
variable "resource_group_name" { type = string }
variable "environment" { type = string }
variable "tenant_id" { type = string }
variable "storage_account_name" { type = string }
variable "key_vault_name" { type = string }
variable "logs_workspace_name" { type = string }
variable "logs_daily_quota_gb" { type = number }
variable "private_endpoint_subnet_id" { type = string }
variable "virtual_network_id" { type = string }
variable "private_dns_zone_ids" { type = map(string) }
variable "workload_secret_names" { type = set(string) }
variable "tags" { type = map(string) }

locals {
  zone_names = {
    blob  = "privatelink.blob.core.windows.net"
    vault = "privatelink.vaultcore.azure.net"
  }
}

# The trusted-services bypass is deliberately disabled for this private-endpoint-only account.
#trivy:ignore:AZU-0010
resource "azurerm_storage_account" "artifacts" {
  name                            = var.storage_account_name
  location                        = var.location
  resource_group_name             = var.resource_group_name
  account_tier                    = "Standard"
  account_replication_type        = "LRS"
  min_tls_version                 = "TLS1_2"
  https_traffic_only_enabled      = true
  public_network_access_enabled   = false
  shared_access_key_enabled       = false
  allow_nested_items_to_be_public = false
  tags                            = var.tags

  network_rules {
    default_action = "Deny"
    bypass         = ["None"]
  }

  blob_properties {
    versioning_enabled = true
    delete_retention_policy {
      days = var.environment == "prod" ? 30 : 7
    }
    container_delete_retention_policy {
      days = var.environment == "prod" ? 30 : 7
    }
  }
}

resource "azurerm_storage_container" "artifact" {
  for_each = toset(["quarantine", "published"])

  name                  = each.key
  storage_account_id    = azurerm_storage_account.artifacts.id
  container_access_type = "private"
}

resource "azurerm_key_vault" "this" {
  name                          = var.key_vault_name
  location                      = var.location
  resource_group_name           = var.resource_group_name
  tenant_id                     = var.tenant_id
  sku_name                      = "standard"
  rbac_authorization_enabled    = true
  public_network_access_enabled = false
  purge_protection_enabled      = true
  soft_delete_retention_days    = var.environment == "prod" ? 90 : 14
  tags                          = var.tags

  network_acls {
    bypass         = "None"
    default_action = "Deny"
  }
}

resource "azurerm_private_dns_zone" "workload" {
  for_each = { for key, zone in local.zone_names : key => zone if !contains(keys(var.private_dns_zone_ids), key) }

  name                = each.value
  resource_group_name = var.resource_group_name
  tags                = var.tags
}

resource "azurerm_private_dns_zone_virtual_network_link" "workload" {
  for_each = azurerm_private_dns_zone.workload

  name                  = "${var.name}-${each.key}"
  resource_group_name   = var.resource_group_name
  private_dns_zone_name = each.value.name
  virtual_network_id    = var.virtual_network_id
  registration_enabled  = false
  tags                  = var.tags
}

resource "azurerm_private_endpoint" "workload" {
  for_each = local.zone_names

  name                = "${var.name}-${each.key}-pe"
  location            = var.location
  resource_group_name = var.resource_group_name
  subnet_id           = var.private_endpoint_subnet_id
  tags                = var.tags

  private_service_connection {
    name                           = each.key
    is_manual_connection           = false
    private_connection_resource_id = each.key == "blob" ? azurerm_storage_account.artifacts.id : azurerm_key_vault.this.id
    subresource_names              = [each.key]
  }

  private_dns_zone_group {
    name                 = "default"
    private_dns_zone_ids = [try(var.private_dns_zone_ids[each.key], azurerm_private_dns_zone.workload[each.key].id)]
  }

  lifecycle {
    precondition {
      condition     = !contains(keys(var.private_dns_zone_ids), each.key) || try(endswith(lower(var.private_dns_zone_ids[each.key]), "/privatednszones/${each.value}"), false)
      error_message = "The existing DNS zone ID must match the private endpoint service."
    }
  }
}

resource "azurerm_user_assigned_identity" "workload" {
  name                = "${var.name}-workload"
  location            = var.location
  resource_group_name = var.resource_group_name
  tags                = var.tags
}

resource "azurerm_role_assignment" "published_reader" {
  scope                            = azurerm_storage_container.artifact["published"].id
  role_definition_name             = "Storage Blob Data Reader"
  principal_id                     = azurerm_user_assigned_identity.workload.principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_role_assignment" "requested_secret_reader" {
  for_each = var.workload_secret_names

  scope                            = "${azurerm_key_vault.this.id}/secrets/${each.key}"
  role_definition_name             = "Key Vault Secrets User"
  principal_id                     = azurerm_user_assigned_identity.workload.principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_log_analytics_workspace" "this" {
  name                = var.logs_workspace_name
  location            = var.location
  resource_group_name = var.resource_group_name
  sku                 = "PerGB2018"
  retention_in_days   = var.environment == "prod" ? 90 : 30
  daily_quota_gb      = var.logs_daily_quota_gb
  tags                = var.tags
}

resource "azurerm_monitor_diagnostic_setting" "vault" {
  name                       = "vault-audit"
  target_resource_id         = azurerm_key_vault.this.id
  log_analytics_workspace_id = azurerm_log_analytics_workspace.this.id

  enabled_log {
    category = "AuditEvent"
  }
}

resource "azurerm_monitor_diagnostic_setting" "blob" {
  name                       = "artifact-blob-audit"
  target_resource_id         = "${azurerm_storage_account.artifacts.id}/blobServices/default"
  log_analytics_workspace_id = azurerm_log_analytics_workspace.this.id

  dynamic "enabled_log" {
    for_each = toset(["StorageRead", "StorageWrite", "StorageDelete"])
    content {
      category = enabled_log.key
    }
  }
}

output "key_vault_id" { value = azurerm_key_vault.this.id }
output "key_vault_uri" { value = azurerm_key_vault.this.vault_uri }
output "artifact_storage_id" { value = azurerm_storage_account.artifacts.id }
output "artifact_storage_name" { value = azurerm_storage_account.artifacts.name }
output "artifact_container_ids" { value = { for name, container in azurerm_storage_container.artifact : name => container.id } }
output "log_analytics_workspace_id" { value = azurerm_log_analytics_workspace.this.id }
output "workload_identity_id" { value = azurerm_user_assigned_identity.workload.id }
output "workload_identity_client_id" { value = azurerm_user_assigned_identity.workload.client_id }
output "workload_identity_principal_id" { value = azurerm_user_assigned_identity.workload.principal_id }
output "private_endpoint_ids" { value = { for name, endpoint in azurerm_private_endpoint.workload : name => endpoint.id } }
output "private_dns_zone_ids" {
  value = merge(
    { for name, zone in azurerm_private_dns_zone.workload : name => zone.id },
    var.private_dns_zone_ids,
  )
}
