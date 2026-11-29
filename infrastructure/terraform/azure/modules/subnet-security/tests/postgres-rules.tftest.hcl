mock_provider "azurerm" {}

variables {
  name                = "fixture-nsg"
  resource_group_name = "fixture-rg"
  location            = "centralindia"
  subnet_id           = "/subscriptions/11111111-1111-4111-8111-111111111111/resourceGroups/fixture-rg/providers/Microsoft.Network/virtualNetworks/fixture-vnet/subnets/database"
  tags                = {}
}

run "subnet_without_postgres_access" {
  command = plan

  assert {
    condition     = length(azurerm_network_security_rule.postgres) == 0
    error_message = "Non-database subnets should omit PostgreSQL access rules."
  }
}

run "database_subnet" {
  command = plan

  variables {
    postgres_access = {
      destination = "10.20.3.0/24"
      sources     = ["10.20.1.0/24", "10.20.3.0/24"]
    }
  }

  assert {
    condition = (
      azurerm_network_security_rule.postgres["AllowPostgresClients"].priority == 100 &&
      length(azurerm_network_security_rule.postgres["AllowPostgresClients"].source_address_prefixes) == 2 &&
      azurerm_network_security_rule.postgres["DenyOtherPostgresClients"].access == "Deny" &&
      azurerm_network_security_rule.postgres["DenyOtherPostgresClients"].priority == 110
    )
    error_message = "PostgreSQL access should allow approved networks before denying other clients."
  }
}
