data "azurerm_resource_group" "target" {
  name = var.resource_group_name
}

resource "azurerm_user_assigned_identity" "dataops_ci" {
  name                = var.identity_name
  location            = var.location
  resource_group_name = data.azurerm_resource_group.target.name
  tags                = var.tags
}

resource "azurerm_federated_identity_credential" "ci" {
  name                = "dataops-ci"
  resource_group_name = data.azurerm_resource_group.target.name
  parent_id           = azurerm_user_assigned_identity.dataops_ci.id
  issuer              = var.oidc_issuer
  subject             = var.oidc_subject
  audience            = [var.oidc_audience]
}

resource "azurerm_storage_account" "data_lake" {
  name                            = var.storage_account_name
  resource_group_name             = data.azurerm_resource_group.target.name
  location                        = var.location
  account_tier                    = "Standard"
  account_replication_type        = "ZRS"
  account_kind                    = "StorageV2"
  min_tls_version                 = "TLS1_2"
  https_traffic_only_enabled      = true
  public_network_access_enabled   = true
  allow_nested_items_to_be_public = false
  shared_access_key_enabled       = false
  tags                            = var.tags

  blob_properties {
    versioning_enabled = true
    delete_retention_policy {
      days = 30
    }
    container_delete_retention_policy {
      days = 30
    }
  }
}

resource "azurerm_storage_container" "data_lake" {
  name                  = var.container_name
  storage_account_id    = azurerm_storage_account.data_lake.id
  container_access_type = "private"
}

resource "azurerm_role_assignment" "blob_data" {
  scope                = azurerm_storage_account.data_lake.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = azurerm_user_assigned_identity.dataops_ci.principal_id
}

resource "azurerm_data_factory" "dataops" {
  name                = var.data_factory_name
  location            = var.location
  resource_group_name = data.azurerm_resource_group.target.name
  identity {
    type = "SystemAssigned"
  }
  tags = var.tags
}

resource "azurerm_role_assignment" "data_factory" {
  scope                = azurerm_data_factory.dataops.id
  role_definition_name = "Data Factory Contributor"
  principal_id         = azurerm_user_assigned_identity.dataops_ci.principal_id
}
