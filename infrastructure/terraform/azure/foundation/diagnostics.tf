resource "azurerm_monitor_diagnostic_setting" "artifact_access" {
  name                           = "artifact-access"
  target_resource_id             = "${azurerm_storage_account.artifacts.id}/blobServices/default"
  log_analytics_workspace_id     = azurerm_log_analytics_workspace.marketplace.id
  log_analytics_destination_type = "Dedicated"

  enabled_log {
    category = "StorageRead"
  }
  enabled_log {
    category = "StorageWrite"
  }
  enabled_log {
    category = "StorageDelete"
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


resource "azurerm_monitor_diagnostic_setting" "artifact_queue" {
  name                           = "artifact-queue"
  target_resource_id             = "${azurerm_storage_account.artifacts.id}/queueServices/default"
  log_analytics_workspace_id     = azurerm_log_analytics_workspace.marketplace.id
  log_analytics_destination_type = "Dedicated"

  enabled_log {
    category = "StorageRead"
  }
  enabled_log {
    category = "StorageWrite"
  }
  enabled_log {
    category = "StorageDelete"
  }
}
