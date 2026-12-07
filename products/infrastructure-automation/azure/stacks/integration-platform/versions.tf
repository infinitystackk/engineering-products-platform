terraform {
  required_version = "~> 1.11.4"
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "= 4.60.0"
    }
  }
  backend "azurerm" {
    use_azuread_auth = true
    use_oidc         = true
  }
}
provider "azurerm" {
  features {}
  subscription_id                 = var.subscription_id
  tenant_id                       = var.tenant_id
  resource_provider_registrations = "none"
}
