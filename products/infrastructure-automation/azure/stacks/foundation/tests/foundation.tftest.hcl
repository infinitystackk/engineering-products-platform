mock_provider "azurerm" {
  mock_data "azurerm_resource_group" {
    defaults = {
      name     = "test-foundation-rg"
      location = "centralindia"
    }
  }
}

variables {
  environment          = "prod"
  subscription_id      = "00000000-0000-0000-0000-000000000001"
  tenant_id            = "00000000-0000-0000-0000-000000000002"
  location             = "centralindia"
  name_prefix          = "acceptance"
  resource_group_name  = "test-foundation-rg"
  address_space        = ["10.40.0.0/16"]
  storage_account_name = "testprodartifacts"
  key_vault_name       = "test-prod-vault"
  logs_workspace_name  = "test-prod-logs"
  subnets = {
    aks               = { address_prefixes = ["10.40.4.0/22"] }
    private_endpoints = { address_prefixes = ["10.40.10.0/24"] }
  }
  workload_secret_names = ["example-secret"]
}

run "production_foundation_plan" {
  command = plan

  assert {
    condition     = output.resource_group_name == "test-foundation-rg" && length(output.subnet_ids) == 2
    error_message = "Foundation must reuse the selected resource group and export the two configured subnets."
  }

  assert {
    condition     = output.egress_public_ip == null && length(output.artifact_container_ids) == 2
    error_message = "The baseline must omit public NAT and expose only the two intended artifact containers."
  }
}

run "reject_missing_private_endpoint_subnet" {
  command = plan

  variables {
    subnets = {
      aks = { address_prefixes = ["10.40.4.0/22"] }
    }
  }

  expect_failures = [var.subnets]
}

run "test_explicit_egress" {
  command = plan

  module {
    source = "../../modules/foundation/network"
  }

  variables {
    name                = "acceptance-test"
    resource_group_name = "test-foundation-rg"
    enable_nat_gateway  = true
    tags                = {}
    subnets = {
      private_endpoints = { address_prefixes = ["10.40.10.0/24"] }
      apps = {
        address_prefixes      = ["10.40.4.0/22"]
        nat_enabled           = true
        associate_route_table = true
      }
    }
  }

  assert {
    condition     = length(azurerm_public_ip.egress) == 1 && keys(azurerm_subnet_nat_gateway_association.egress) == ["apps"] && keys(azurerm_subnet_route_table_association.subnet) == ["apps"]
    error_message = "NAT and routing should only attach to the subnet that opted in."
  }

  assert {
    condition     = alltrue([for subnet in azurerm_subnet.this : !subnet.default_outbound_access_enabled]) && length(azurerm_subnet_network_security_group_association.subnet) == 2
    error_message = "All workloads must omit default egress and receive their subnet NSG."
  }
}

run "test_private_services_and_scoped_rbac" {
  command = plan

  module {
    source = "../../modules/foundation/security"
  }

  variables {
    name                       = "acceptance-prod"
    resource_group_name        = "test-foundation-rg"
    logs_daily_quota_gb        = 2
    tags                       = {}
    workload_secret_names      = ["example-secret"]
    virtual_network_id         = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/dummy/providers/Microsoft.Network/virtualNetworks/dummy"
    private_endpoint_subnet_id = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/dummy/providers/Microsoft.Network/virtualNetworks/dummy/subnets/private-endpoints"
    private_dns_zone_ids = {
      vault = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/dns/providers/Microsoft.Network/privateDnsZones/privatelink.vaultcore.azure.net"
    }
  }

  assert {
    condition     = !azurerm_storage_account.artifacts.public_network_access_enabled && one(azurerm_storage_account.artifacts.network_rules).default_action == "Deny" && one(azurerm_storage_account.artifacts.network_rules).bypass == toset(["None"]) && !azurerm_storage_account.artifacts.shared_access_key_enabled && azurerm_storage_account.artifacts.blob_properties[0].versioning_enabled
    error_message = "Artifact storage must be private, keyless and versioned."
  }

  assert {
    condition     = !azurerm_key_vault.this.public_network_access_enabled && azurerm_key_vault.this.rbac_authorization_enabled && azurerm_key_vault.this.purge_protection_enabled
    error_message = "Use a private RBAC vault with purge protection."
  }

  assert {
    condition     = azurerm_role_assignment.published_reader.role_definition_name == "Storage Blob Data Reader" && keys(azurerm_role_assignment.requested_secret_reader) == ["example-secret"]
    error_message = "Authorization must be read-only on the published container and limited to the configured secret."
  }

  assert {
    condition     = keys(azurerm_private_dns_zone.workload) == ["blob"] && length(azurerm_private_endpoint.workload) == 2
    error_message = "Create a private endpoint for each service and leave the existing vault DNS zone under its existing ownership."
  }
}
