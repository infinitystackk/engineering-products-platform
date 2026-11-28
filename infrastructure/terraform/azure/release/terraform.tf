terraform {
  required_version = ">= 1.11.0, < 2.0.0"
  backend "azurerm" {
    use_azuread_auth = true
    use_oidc         = true
    use_cli          = false
  }
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.60.0"
    }
  }
}

provider "azurerm" {
  features {}
  use_oidc                        = true
  use_cli                         = false
  resource_provider_registrations = "none"
  storage_use_azuread             = true
}

variable "resource_group" {
  type = string
}

data "azurerm_resource_group" "deployment" {
  name = var.resource_group
}

variable "tags" {
  type = map(string)
  default = {
    application = "engineering-products-platform"
    environment = "production"
  }
}
