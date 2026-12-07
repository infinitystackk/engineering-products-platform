terraform {
  required_providers {
    azurerm = {
      source = "hashicorp/azurerm"
    }
  }
}

variable "name" { type = string }
variable "location" { type = string }
variable "resource_group_name" { type = string }
variable "address_space" { type = list(string) }
variable "tags" { type = map(string) }
variable "enable_nat_gateway" { type = bool }
variable "subnets" {
  type = map(object({
    address_prefixes      = list(string)
    nat_enabled           = optional(bool, false)
    associate_route_table = optional(bool, false)
    delegation = optional(object({
      service = string
      actions = list(string)
    }))
  }))
}

resource "azurerm_virtual_network" "this" {
  name                = "${var.name}-vnet"
  location            = var.location
  resource_group_name = var.resource_group_name
  address_space       = var.address_space
  tags                = var.tags
}

resource "azurerm_subnet" "this" {
  for_each = var.subnets

  name                            = replace(each.key, "_", "-")
  resource_group_name             = var.resource_group_name
  virtual_network_name            = azurerm_virtual_network.this.name
  address_prefixes                = each.value.address_prefixes
  default_outbound_access_enabled = false

  dynamic "delegation" {
    for_each = each.value.delegation == null ? [] : [each.value.delegation]
    content {
      name = "workload"
      service_delegation {
        name    = delegation.value.service
        actions = delegation.value.actions
      }
    }
  }

  lifecycle {
    precondition {
      condition     = !each.value.nat_enabled || var.enable_nat_gateway
      error_message = "A subnet requested NAT while the NAT gateway is disabled."
    }
  }
}

resource "azurerm_network_security_group" "subnet" {
  for_each = var.subnets

  name                = "${var.name}-${replace(each.key, "_", "-")}-nsg"
  location            = var.location
  resource_group_name = var.resource_group_name
  tags                = var.tags
}

resource "azurerm_subnet_network_security_group_association" "subnet" {
  for_each = var.subnets

  subnet_id                 = azurerm_subnet.this[each.key].id
  network_security_group_id = azurerm_network_security_group.subnet[each.key].id
}

resource "azurerm_route_table" "shared" {
  count = anytrue([for subnet in values(var.subnets) : subnet.associate_route_table]) ? 1 : 0

  name                = "${var.name}-rt"
  location            = var.location
  resource_group_name = var.resource_group_name
  tags                = var.tags
}

resource "azurerm_subnet_route_table_association" "subnet" {
  for_each = { for name, subnet in var.subnets : name => subnet if subnet.associate_route_table }

  subnet_id      = azurerm_subnet.this[each.key].id
  route_table_id = azurerm_route_table.shared[0].id
}

resource "azurerm_public_ip" "egress" {
  count = var.enable_nat_gateway ? 1 : 0

  name                = "${var.name}-egress"
  location            = var.location
  resource_group_name = var.resource_group_name
  allocation_method   = "Static"
  sku                 = "Standard"
  tags                = var.tags
}

resource "azurerm_nat_gateway" "egress" {
  count = var.enable_nat_gateway ? 1 : 0

  name                = "${var.name}-nat"
  location            = var.location
  resource_group_name = var.resource_group_name
  sku_name            = "Standard"
  tags                = var.tags
}

resource "azurerm_nat_gateway_public_ip_association" "egress" {
  count = var.enable_nat_gateway ? 1 : 0

  nat_gateway_id       = azurerm_nat_gateway.egress[0].id
  public_ip_address_id = azurerm_public_ip.egress[0].id
}

resource "azurerm_subnet_nat_gateway_association" "egress" {
  for_each = { for name, subnet in var.subnets : name => subnet if subnet.nat_enabled && var.enable_nat_gateway }

  subnet_id      = azurerm_subnet.this[each.key].id
  nat_gateway_id = azurerm_nat_gateway.egress[0].id
  depends_on     = [azurerm_nat_gateway_public_ip_association.egress]
}

output "virtual_network_id" { value = azurerm_virtual_network.this.id }
output "subnet_ids" { value = { for name, subnet in azurerm_subnet.this : name => subnet.id } }
output "network_security_group_ids" { value = { for name, nsg in azurerm_network_security_group.subnet : name => nsg.id } }
output "egress_public_ip" { value = try(azurerm_public_ip.egress[0].ip_address, null) }
