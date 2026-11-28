mock_provider "azurerm" {}
mock_provider "azuread" {}

variables {
  client_id                       = "11111111-1111-1111-1111-111111111111"
  secret_operator_group_object_id = "22222222-2222-2222-2222-222222222222"
}

override_data {
  target = data.azurerm_resource_group.deployment
  values = {
    id = "/subscriptions/33333333-3333-3333-3333-333333333333/resourceGroups/engineerings-product-platform-rg"
  }
}

override_data {
  target = data.azuread_service_principal.deployment
  values = {
    object_id = "44444444-4444-4444-4444-444444444444"
  }
}

run "existing_container_is_read_only" {
  command = plan

  override_data {
    target = data.azurerm_storage_container.production
    values = {
      container_access_type = "private"
      id                    = "/subscriptions/33333333-3333-3333-3333-333333333333/resourceGroups/engineerings-product-platform-rg/providers/Microsoft.Storage/storageAccounts/tfstaterk/blobServices/default/containers/tfstate"
    }
  }

  assert {
    condition     = length(azurerm_storage_container.production) == 0
    error_message = "By default bootstrap must only reference the existing container."
  }
}

run "absent_container_requires_explicit_creation" {
  command = plan

  variables {
    create_state_container = true
  }

  assert {
    condition     = length(data.azurerm_storage_container.production) == 0 && azurerm_storage_container.production[0].container_access_type == "private"
    error_message = "The approved creation path must plan exactly one private production container."
  }
}
