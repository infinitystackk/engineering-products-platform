variable "private_endpoint_cidr" {
  type        = string
  description = "An unused subnet CIDR inside the marketplace virtual network for workload private endpoints."
  validation {
    condition     = can(cidrhost(var.private_endpoint_cidr, 4))
    error_message = "Provide a valid CIDR with room for Azure reserved addresses and private endpoints."
  }
}

locals {
  endpoint_targets = {
    artifacts = {
      id       = azurerm_storage_account.artifacts.id
      service  = "blob"
      dns_zone = "blob"
    }
    api = {
      id       = azurerm_key_vault.marketplace["api"].id
      service  = "vault"
      dns_zone = "vault"
    }
    migration = {
      id       = azurerm_key_vault.marketplace["migration"].id
      service  = "vault"
      dns_zone = "vault"
    }
  }
  endpoint_dns_zones = {
    blob  = "privatelink.blob.core.windows.net"
    vault = "privatelink.vaultcore.azure.net"
  }
}

resource "azurerm_subnet" "private_endpoints" {
  name                 = "private-endpoints"
  resource_group_name  = local.group.name
  virtual_network_name = azurerm_virtual_network.marketplace.name
  address_prefixes     = [var.private_endpoint_cidr]

  private_endpoint_network_policies = "NetworkSecurityGroupEnabled"
}

resource "azurerm_private_dns_zone" "workload" {
  for_each            = local.endpoint_dns_zones
  name                = each.value
  resource_group_name = local.group.name
}

resource "azurerm_private_dns_zone_virtual_network_link" "workload" {
  for_each              = azurerm_private_dns_zone.workload
  name                  = "marketplace"
  resource_group_name   = local.group.name
  private_dns_zone_name = each.value.name
  virtual_network_id    = azurerm_virtual_network.marketplace.id
}

resource "azurerm_private_endpoint" "workload" {
  for_each            = local.endpoint_targets
  name                = "${local.prefix}-${each.key}-pe"
  resource_group_name = local.group.name
  location            = var.location
  subnet_id           = azurerm_subnet.private_endpoints.id
  tags                = var.tags

  depends_on = [module.private_endpoint_security]

  private_service_connection {
    name                           = each.key
    private_connection_resource_id = each.value.id
    subresource_names              = [each.value.service]
    is_manual_connection           = false
  }

  private_dns_zone_group {
    name                 = each.value.dns_zone
    private_dns_zone_ids = [azurerm_private_dns_zone.workload[each.value.dns_zone].id]
  }
}

module "private_endpoint_security" {
  source              = "../modules/subnet-security"
  name                = "${local.prefix}-private-endpoints-nsg"
  location            = var.location
  resource_group_name = local.group.name
  tags                = var.tags
  subnet_id           = azurerm_subnet.private_endpoints.id
}
