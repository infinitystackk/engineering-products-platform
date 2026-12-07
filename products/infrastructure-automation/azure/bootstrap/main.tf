terraform {
  required_version = "~> 1.11.0"
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "= 4.60.0"
    }
  }
}

provider "azurerm" {
  features {}
  subscription_id                 = var.subscription_id
  tenant_id                       = var.tenant_id
  resource_provider_registrations = "none"
  storage_use_azuread             = true
}

data "azurerm_resource_group" "state" {
  name = var.state_resource_group_name
}

data "azurerm_resource_group" "workload" {
  for_each = var.workload_resource_groups
  name     = each.value
}

# The trusted-services bypass is deliberately disabled for this private-endpoint-only account.
#trivy:ignore:AZU-0010
resource "azurerm_storage_account" "state" {
  name                            = var.state_storage_account_name
  resource_group_name             = data.azurerm_resource_group.state.name
  location                        = var.location
  account_tier                    = "Standard"
  account_replication_type        = "ZRS"
  min_tls_version                 = "TLS1_2"
  https_traffic_only_enabled      = true
  allow_nested_items_to_be_public = false
  public_network_access_enabled   = false
  shared_access_key_enabled       = false
  default_to_oauth_authentication = true
  tags                            = var.tags

  network_rules {
    default_action = "Deny"
    bypass         = ["None"]
  }

  blob_properties {
    versioning_enabled = true
    delete_retention_policy {
      days = 30
    }
    container_delete_retention_policy {
      days = 30
    }
  }

  lifecycle {
    prevent_destroy = true
    precondition {
      condition = alltrue([for name in values(var.workload_resource_groups) :
        lower(name) != lower(var.state_resource_group_name)
      ])
      error_message = "State and workload resource groups must be separate."
    }
  }
}

resource "azurerm_private_endpoint" "state" {
  name                = "${var.state_storage_account_name}-blob"
  resource_group_name = data.azurerm_resource_group.state.name
  location            = var.location
  subnet_id           = var.state_endpoint_subnet_id
  tags                = var.tags
  private_service_connection {
    name                           = "terraform-state-blob"
    private_connection_resource_id = azurerm_storage_account.state.id
    subresource_names              = ["blob"]
    is_manual_connection           = false
  }
  private_dns_zone_group {
    name                 = "blob"
    private_dns_zone_ids = [var.state_blob_private_dns_zone_id]
  }
}

resource "azurerm_storage_container" "state" {
  for_each              = var.workload_resource_groups
  name                  = "terraform-${each.key}"
  storage_account_id    = azurerm_storage_account.state.id
  container_access_type = "private"
  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_user_assigned_identity" "pipeline" {
  for_each            = var.pipelines
  name                = "tf-${each.key}"
  resource_group_name = data.azurerm_resource_group.state.name
  location            = var.location
  tags                = var.tags
}

resource "azurerm_federated_identity_credential" "pipeline" {
  for_each            = { for name, pipeline in var.pipelines : name => pipeline if pipeline.issuer != null }
  name                = "pipeline"
  resource_group_name = data.azurerm_resource_group.state.name
  parent_id           = azurerm_user_assigned_identity.pipeline[each.key].id
  audience            = ["api://AzureADTokenExchange"]
  issuer              = each.value.issuer
  subject             = each.value.subject
}

resource "azurerm_role_assignment" "state" {
  for_each             = var.pipelines
  scope                = "${azurerm_storage_account.state.id}/blobServices/default/containers/${azurerm_storage_container.state[each.value.environment].name}"
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azurerm_user_assigned_identity.pipeline[each.key].principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "plan" {
  for_each             = { for name, pipeline in var.pipelines : name => pipeline if pipeline.phase == "plan" }
  scope                = data.azurerm_resource_group.workload[each.value.environment].id
  role_definition_name = "Reader"
  principal_id         = azurerm_user_assigned_identity.pipeline[each.key].principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "apply" {
  for_each           = { for name, pipeline in var.pipelines : name => pipeline if pipeline.phase == "apply" }
  scope              = data.azurerm_resource_group.workload[each.value.environment].id
  role_definition_id = each.value.apply_role_definition_id
  principal_id       = azurerm_user_assigned_identity.pipeline[each.key].principal_id
  principal_type     = "ServicePrincipal"
}

output "state_backend" {
  value = { for environment, container in azurerm_storage_container.state : environment => {
    resource_group_name  = data.azurerm_resource_group.state.name
    storage_account_name = azurerm_storage_account.state.name
    container_name       = container.name
  } }
}

output "pipeline_client_ids" {
  value = { for name, identity in azurerm_user_assigned_identity.pipeline : name => identity.client_id }
}
