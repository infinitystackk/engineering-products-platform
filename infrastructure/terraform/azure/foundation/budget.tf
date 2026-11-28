resource "azurerm_consumption_budget_resource_group" "marketplace" {
  name              = "${var.name_prefix}-monthly"
  resource_group_id = data.azurerm_resource_group.deployment.id
  amount            = var.monthly_budget
  time_grain        = "Monthly"

  time_period {
    start_date = var.budget_start_date
  }

  dynamic "notification" {
    for_each = {
      actual_50    = { threshold = 50, type = "Actual" }
      actual_75    = { threshold = 75, type = "Actual" }
      actual_90    = { threshold = 90, type = "Actual" }
      actual_100   = { threshold = 100, type = "Actual" }
      forecast_100 = { threshold = 100, type = "Forecasted" }
    }
    content {
      enabled        = true
      operator       = "GreaterThanOrEqualTo"
      threshold      = notification.value.threshold
      threshold_type = notification.value.type
      contact_emails = [var.alert_email]
    }
  }
}
