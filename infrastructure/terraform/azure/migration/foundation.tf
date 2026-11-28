variable "name_prefix" { type = string }

data "azurerm_container_app_environment" "marketplace" {
  name                = "${var.name_prefix}-apps"
  resource_group_name = var.resource_group
}

data "azurerm_container_registry" "marketplace" {
  name                = "${var.name_prefix}acr"
  resource_group_name = var.resource_group
}

data "azurerm_key_vault" "marketplace" {
  name                = "${var.name_prefix}-migration-kv"
  resource_group_name = var.resource_group
}
