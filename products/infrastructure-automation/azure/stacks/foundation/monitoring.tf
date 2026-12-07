variable "artifact_availability_alert" {
  description = "Optional Azure Monitor notification for low artifact storage availability."
  type = object({
    email                = string
    minimum_availability = optional(number, 99.9)
  })
  default = null

  validation {
    condition = var.artifact_availability_alert == null ? true : (
      can(regex("^[^@[:space:]]+@[^@[:space:]]+[.][^@[:space:]]+$", var.artifact_availability_alert.email)) &&
      var.artifact_availability_alert.minimum_availability > 0 &&
      var.artifact_availability_alert.minimum_availability <= 100
    )
    error_message = "Supply a valid operations email and a minimum availability percentage greater than zero and no greater than 100."
  }
}

resource "azurerm_monitor_action_group" "artifact_availability" {
  count               = var.artifact_availability_alert == null ? 0 : 1
  name                = "${local.name}-artifact-availability"
  resource_group_name = data.azurerm_resource_group.target.name
  short_name          = "${var.environment}-blob"
  tags                = local.tags

  email_receiver {
    name                    = "operations"
    email_address           = var.artifact_availability_alert.email
    use_common_alert_schema = true
  }
}

resource "azurerm_monitor_metric_alert" "artifact_availability" {
  count               = var.artifact_availability_alert == null ? 0 : 1
  name                = "${local.name}-artifact-availability"
  resource_group_name = data.azurerm_resource_group.target.name
  scopes              = [module.security.artifact_storage_id]
  description         = "The artifact storage account's average availability dropped below the configured percentage."
  frequency           = "PT5M"
  window_size         = "PT15M"
  severity            = 2
  auto_mitigate       = true
  tags                = local.tags

  criteria {
    metric_namespace = "Microsoft.Storage/storageAccounts"
    metric_name      = "Availability"
    aggregation      = "Average"
    operator         = "LessThan"
    threshold        = var.artifact_availability_alert.minimum_availability
  }

  action {
    action_group_id = azurerm_monitor_action_group.artifact_availability[0].id
  }
}
