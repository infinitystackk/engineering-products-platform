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
  for_each = var.postgres_access == null ? toset([]) : toset([
    "AllowPostgresClients",
    "DenyOtherPostgresClients",
  ])

  name                        = each.key
  priority                    = each.key == "AllowPostgresClients" ? 100 : 110
  direction                   = "Inbound"
  access                      = each.key == "AllowPostgresClients" ? "Allow" : "Deny"
  protocol                    = "Tcp"
  source_port_range           = "*"
  destination_port_range      = "5432"
  source_address_prefix       = each.key == "DenyOtherPostgresClients" ? "*" : null
  source_address_prefixes     = each.key == "AllowPostgresClients" ? var.postgres_access.sources : null
  destination_address_prefix  = var.postgres_access.destination
  resource_group_name         = var.resource_group_name
  network_security_group_name = azurerm_network_security_group.subnet.name
}

resource "azurerm_subnet_network_security_group_association" "subnet" {
  subnet_id                 = var.subnet_id
  network_security_group_id = azurerm_network_security_group.subnet.id
}
