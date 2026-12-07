mock_provider "azurerm" {}

override_data {
  target = data.azurerm_resource_group.workload["dev"]
  values = { id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/work-dev" }
}

variables {
  subscription_id                = "00000000-0000-0000-0000-000000000000"
  tenant_id                      = "00000000-0000-0000-0000-000000000000"
  location                       = "centralindia"
  state_resource_group_name      = "state-fixture"
  state_storage_account_name     = "statestoragefixture"
  state_endpoint_subnet_id       = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/state-fixture/providers/Microsoft.Network/virtualNetworks/state-fixture/subnets/private"
  state_blob_private_dns_zone_id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/state-fixture/providers/Microsoft.Network/privateDnsZones/privatelink.blob.core.windows.net"
  workload_resource_groups       = { dev = "work-dev", test = "work-test", staging = "work-stage", prod = "work-prod" }
  pipelines = {
    dev-plan = {
      environment = "dev"
      phase       = "plan"
      issuer      = "https://token.actions.githubusercontent.com"
      subject     = "repo:example/example:environment:infra-plan-dev"
    }
  }
}

run "state_is_private_and_environments_have_distinct_containers" {
  command = plan

  assert {
    condition     = !azurerm_storage_account.state.public_network_access_enabled && one(azurerm_storage_account.state.network_rules).default_action == "Deny" && one(azurerm_storage_account.state.network_rules).bypass == toset(["None"]) && !azurerm_storage_account.state.shared_access_key_enabled
    error_message = "State cannot be accessed over the public endpoint or account keys."
  }

  assert {
    condition     = alltrue([for env, container in azurerm_storage_container.state : container.name == "terraform-${env}" && container.container_access_type == "private"])
    error_message = "Every environment requires a distinct private container."
  }

  assert {
    condition     = azurerm_role_assignment.plan["dev-plan"].role_definition_name == "Reader" && length(azurerm_role_assignment.apply) == 0
    error_message = "The plan identity must not receive a provisioning role."
  }
}

run "state_group_cannot_also_host_workloads" {
  command = plan
  variables {
    workload_resource_groups = { dev = "state-fixture", test = "work-test", staging = "work-stage", prod = "work-prod" }
  }
  expect_failures = [azurerm_storage_account.state]
}
