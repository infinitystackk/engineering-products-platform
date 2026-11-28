terraform {
  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = ">= 4.81.0, < 5.0.0"
    }
  }
}

variable "name" { type = string }
variable "resource_group_name" { type = string }
variable "location" { type = string }
variable "subnet_id" { type = string }
variable "tags" { type = map(string) }

variable "postgres_access" {
  type = object({
    destination = string
    sources     = list(string)
  })
  default = null
}

resource "azurerm_network_security_group" "subnet" {
  name                = var.name
  resource_group_name = var.resource_group_name
  location            = var.location
  tags                = var.tags
}

resource "azurerm_network_security_rule" "postgres" {
  for_each = var.postgres_access == null ? {} : {
    AllowPostgresClients = {
      priority = 100
      access   = "Allow"
      source   = null
      sources  = var.postgres_access.sources
    }
    DenyOtherPostgresClients = {
      priority = 110
      access   = "Deny"
      source   = "*"
      sources  = null
    }
  }

  name                        = each.key
  priority                    = each.value.priority
  direction                   = "Inbound"
  access                      = each.value.access
  protocol                    = "Tcp"
  source_port_range           = "*"
  destination_port_range      = "5432"
  source_address_prefix       = each.value.source
  source_address_prefixes     = each.value.sources
  destination_address_prefix  = var.postgres_access.destination
  resource_group_name         = var.resource_group_name
  network_security_group_name = azurerm_network_security_group.subnet.name
}

resource "azurerm_subnet_network_security_group_association" "subnet" {
  subnet_id                 = var.subnet_id
  network_security_group_id = azurerm_network_security_group.subnet.id
}
