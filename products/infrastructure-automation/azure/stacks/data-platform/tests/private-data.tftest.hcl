mock_provider "azurerm" {}

variables {
  subscription_id     = "11111111-1111-4111-8111-111111111111"
  tenant_id           = "22222222-2222-4222-8222-222222222222"
  environment         = "test"
  prefix              = "example"
  location            = "eastus2"
  resource_group_name = "example-test"
}

run "default_has_no_optional_data_services" {
  command = plan
  assert {
    condition     = length(azurerm_mssql_server.this) == 0 && length(azurerm_postgresql_flexible_server.this) == 0
    error_message = "Data services are opt-in."
  }
}

run "selected_services_require_entra_and_disable_public_access" {
  command = plan
  variables {
    sql = {
      administrator_login     = "sample-admin"
      administrator_object_id = "33333333-3333-4333-8333-333333333333"
      endpoint_subnet_id      = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/example-test/providers/Microsoft.Network/virtualNetworks/example/subnets/endpoints"
      private_dns_zone_id     = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/example-test/providers/Microsoft.Network/privateDnsZones/privatelink.database.windows.net"
      sku_name                = "S0"
      max_size_gb             = 10
    }
    postgres = {
      administrator_name      = "sample-admin"
      administrator_object_id = "33333333-3333-4333-8333-333333333333"
      delegated_subnet_id     = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/example-test/providers/Microsoft.Network/virtualNetworks/example/subnets/postgres"
      private_dns_zone_id     = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/example-test/providers/Microsoft.Network/privateDnsZones/example.postgres.database.azure.com"
      sku_name                = "B_Standard_B1ms"
      storage_mb              = 32768
    }
  }
  assert {
    condition     = !azurerm_mssql_server.this["main"].public_network_access_enabled && azurerm_mssql_server.this["main"].azuread_administrator[0].azuread_authentication_only
    error_message = "Azure SQL must remain private and Entra-only."
  }
  assert {
    condition     = !azurerm_postgresql_flexible_server.this["main"].public_network_access_enabled && !azurerm_postgresql_flexible_server.this["main"].authentication[0].password_auth_enabled
    error_message = "PostgreSQL must remain private and Entra-only."
  }
}

run "production_sql_rejects_insufficient_recovery" {
  command = plan
  variables {
    environment = "prod"
    sql = {
      administrator_login     = "sample-admin"
      administrator_object_id = "33333333-3333-4333-8333-333333333333"
      endpoint_subnet_id      = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/example-prod/providers/Microsoft.Network/virtualNetworks/example/subnets/endpoints"
      private_dns_zone_id     = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/example-prod/providers/Microsoft.Network/privateDnsZones/privatelink.database.windows.net"
      sku_name                = "S0"
      max_size_gb             = 10
      retention_days          = 7
      geo_backup              = false
    }
  }
  expect_failures = [azurerm_mssql_database.this]
}
