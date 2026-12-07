mock_provider "azurerm" {}

variables {
  subscription_id     = "11111111-1111-4111-8111-111111111111"
  tenant_id           = "22222222-2222-4222-8222-222222222222"
  environment         = "test"
  prefix              = "example"
  location            = "eastus2"
  resource_group_name = "example-test"
}

run "default_has_no_optional_messaging" {
  command = plan
  assert {
    condition     = length(azurerm_servicebus_namespace.this) == 0 && length(azurerm_eventhub_namespace.this) == 0
    error_message = "Messaging must be opt-in."
  }
}

run "selected_services_disable_public_access_and_sas" {
  command = plan
  variables {
    messaging = {
      endpoint_subnet_id  = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/example-test/providers/Microsoft.Network/virtualNetworks/example/subnets/endpoints"
      private_dns_zone_id = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/example-test/providers/Microsoft.Network/privateDnsZones/privatelink.servicebus.windows.net"
      service_bus = {
        send_principal_ids = ["33333333-3333-4333-8333-333333333333"]
      }
      event_hubs = {
        receive_principal_ids = ["44444444-4444-4444-8444-444444444444"]
      }
    }
  }
  assert {
    condition     = !azurerm_servicebus_namespace.this["primary"].public_network_access_enabled && !azurerm_servicebus_namespace.this["primary"].local_auth_enabled
    error_message = "Service Bus must remain private and use Entra authentication."
  }
  assert {
    condition     = !azurerm_eventhub_namespace.this["primary"].public_network_access_enabled && !azurerm_eventhub_namespace.this["primary"].local_authentication_enabled
    error_message = "Event Hubs must remain private and use Entra authentication."
  }
  assert {
    condition     = length(module.namespace_endpoint) == 2 && length(azurerm_role_assignment.bus) == 1 && length(azurerm_role_assignment.hub) == 1
    error_message = "Private endpoints and entity-role assignments must match the reviewed configuration."
  }
}
