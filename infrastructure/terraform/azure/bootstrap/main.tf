terraform {
  required_version = ">= 1.11.0, < 2.0.0"
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.60.0"
    }
    azuread = {
      source  = "hashicorp/azuread"
      version = "~> 3.0"
    }
  }
}

provider "azurerm" {
  features {}
  resource_provider_registrations = "none"
  storage_use_azuread             = true
}

provider "azuread" {}

variable "client_id" {
  type        = string
  description = "Existing Entra application client ID, matching the GitHub CLIENT_ID secret."
}

variable "secret_operator_group_object_id" { type = string }

data "azurerm_resource_group" "deployment" {
  name = "engineerings-product-platform-rg"
}

variable "create_state_container" {
  type        = bool
  default     = false
  description = "Enable only after authenticated inventory confirms tfstate is absent and creation is approved."
}

locals {
  state_account_id = "${data.azurerm_resource_group.deployment.id}/providers/Microsoft.Storage/storageAccounts/tfstaterk"
  state_scope      = var.create_state_container ? azurerm_storage_container.production[0].id : data.azurerm_storage_container.production[0].id
}

resource "azurerm_storage_container" "production" {
  count                 = var.create_state_container ? 1 : 0
  name                  = "tfstate"
  storage_account_id    = local.state_account_id
  container_access_type = "private"

  lifecycle {
    prevent_destroy = true
  }
}

data "azurerm_storage_container" "production" {
  count              = var.create_state_container ? 0 : 1
  name               = "tfstate"
  storage_account_id = local.state_account_id

  lifecycle {
    postcondition {
      condition     = self.container_access_type == "private"
      error_message = "The existing production state container must be private."
    }
  }
}

data "azuread_service_principal" "deployment" {
  client_id = var.client_id
}

resource "azurerm_role_assignment" "github_state" {
  scope                            = local.state_scope
  role_definition_name             = "Storage Blob Data Contributor"
  principal_id                     = data.azuread_service_principal.deployment.object_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_role_assignment" "github_deployment" {
  scope                            = data.azurerm_resource_group.deployment.id
  role_definition_name             = "Contributor"
  principal_id                     = data.azuread_service_principal.deployment.object_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

locals {
  workload_roles = join(", ", [
    "b93aa761-3e63-49ed-ac28-beffa264f7ac", # Container Registry Repository Reader
    "2a1e307c-b015-4ebd-883e-5b7698a07328", # Container Registry Repository Writer
    "4633458b-17de-408a-b874-0445c86b69e6", # Key Vault Secrets User
    "2a2b9908-6ea1-4ae2-8e65-a410df84e7d1", # Storage Blob Data Reader
    "ba92f5b4-2d11-453d-a403-e96b0029c9fe", # Storage Blob Data Contributor
  ])
  secret_officer = "b86a8fe4-44ce-4948-aee5-eccb2c155cd7"
}

resource "azurerm_role_assignment" "github_role_delegation" {
  scope                            = data.azurerm_resource_group.deployment.id
  role_definition_name             = "Role Based Access Control Administrator"
  principal_id                     = data.azuread_service_principal.deployment.object_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
  condition_version                = "2.0"
  condition                        = <<-CONDITION
    (
      (!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'}))
      OR (
        (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.workload_roles}}
          AND @Request[Microsoft.Authorization/roleAssignments:PrincipalType] StringEqualsIgnoreCase 'ServicePrincipal')
        OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] GuidEquals ${local.secret_officer}
          AND @Request[Microsoft.Authorization/roleAssignments:PrincipalId] GuidEquals ${var.secret_operator_group_object_id})
      )
    )
    AND
    (
      (!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'}))
      OR (
        (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${local.workload_roles}}
          AND @Resource[Microsoft.Authorization/roleAssignments:PrincipalType] StringEqualsIgnoreCase 'ServicePrincipal')
        OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] GuidEquals ${local.secret_officer}
          AND @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] GuidEquals ${var.secret_operator_group_object_id})
      )
    )
  CONDITION
}

output "github_environment_variables" {
  value = {
    AZURE_DEPLOYMENT_PRINCIPAL_ID = data.azuread_service_principal.deployment.object_id
    AZURE_SECRET_OPERATOR_GROUP   = var.secret_operator_group_object_id
  }
}
