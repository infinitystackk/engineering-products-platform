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
  subscription_id                 = var.subscription_id
  tenant_id                       = var.tenant_id
  resource_provider_registrations = "none"
}
locals {
  tags = merge(var.tags, { environment = var.environment, managed_by = "terraform" })
}
resource "azurerm_service_plan" "web" {
  name                = "${var.web_app_name}-plan"
  resource_group_name = var.resource_group_name
  location            = var.location
  os_type             = "Linux"
  sku_name            = var.sku_name
  tags                = local.tags
}
resource "azurerm_user_assigned_identity" "web" {
  name                = "${var.web_app_name}-identity"
  resource_group_name = var.resource_group_name
  location            = var.location
  tags                = local.tags
}
resource "azurerm_role_assignment" "secret_read" {
  scope                = var.secret_resource_id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_user_assigned_identity.web.principal_id
  principal_type       = "ServicePrincipal"
}
resource "azurerm_linux_web_app" "web" {
  name                                           = var.web_app_name
  resource_group_name                            = var.resource_group_name
  location                                       = var.location
  service_plan_id                                = azurerm_service_plan.web.id
  https_only                                     = true
  public_network_access_enabled                  = false
  ftp_publish_basic_authentication_enabled       = false
  webdeploy_publish_basic_authentication_enabled = false
  virtual_network_subnet_id                      = var.integration_subnet_id
  key_vault_reference_identity_id                = azurerm_user_assigned_identity.web.id
  tags                                           = local.tags
  app_settings = {
    APPLICATION_SECRET = "@Microsoft.KeyVault(SecretUri=${var.secret_uri})"
  }
  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.web.id]
  }
  site_config {
    vnet_route_all_enabled  = true
    ftps_state              = "Disabled"
    minimum_tls_version     = "1.2"
    scm_minimum_tls_version = "1.2"
    health_check_path       = var.health_check_path
    application_stack {
      dotnet_version = var.dotnet_version
    }
  }
  depends_on = [azurerm_role_assignment.secret_read]
}
resource "azurerm_private_endpoint" "web" {
  name                = "${var.web_app_name}-pe"
  location            = var.location
  resource_group_name = var.resource_group_name
  subnet_id           = var.private_endpoint_subnet_id
  tags                = local.tags
  private_service_connection {
    name                           = "web"
    private_connection_resource_id = azurerm_linux_web_app.web.id
    subresource_names              = ["sites"]
    is_manual_connection           = false
  }
  private_dns_zone_group {
    name                 = "web"
    private_dns_zone_ids = [var.web_dns_zone_id]
  }
}
output "hostname" {
  value = azurerm_linux_web_app.web.default_hostname
}
output "workload_client_id" {
  value = azurerm_user_assigned_identity.web.client_id
}
