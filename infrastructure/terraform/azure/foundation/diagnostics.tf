resource "azurerm_monitor_diagnostic_setting" "artifact_access" {
  name                           = "artifact-access"
  target_resource_id             = "${azurerm_storage_account.artifacts.id}/blobServices/default"
  log_analytics_workspace_id     = azurerm_log_analytics_workspace.marketplace.id
  log_analytics_destination_type = "Dedicated"

  dynamic "enabled_log" {
    for_each = toset(["StorageRead", "StorageWrite", "StorageDelete"])
    content {
      category = enabled_log.value
    }
  }
}

resource "azurerm_monitor_diagnostic_setting" "vault_audit" {
  for_each                       = azurerm_key_vault.marketplace
  name                           = "vault-audit"
  target_resource_id             = each.value.id
  log_analytics_workspace_id     = azurerm_log_analytics_workspace.marketplace.id
  log_analytics_destination_type = "Dedicated"

  enabled_log {
    category = "AuditEvent"
  }
}
