terraform {
  required_providers {
    azurerm = { source = "hashicorp/azurerm" }
  }
}
variable "name" { type = string }
variable "location" { type = string }
variable "resource_group_name" { type = string }
variable "subnet_id" {
  description = "Existing private endpoint subnet resource ID."
  type        = string
}
variable "private_resource_id" { type = string }
variable "subresources" { type = list(string) }
variable "dns_zone_id" {
  description = "Existing service-specific private DNS zone linked to the consuming networks."
  type        = string
}
variable "tags" {
  type    = map(string)
  default = {}
}
resource "azurerm_private_endpoint" "this" {
  name                = var.name
  resource_group_name = var.resource_group_name
  location            = var.location
  subnet_id           = var.subnet_id
  tags                = var.tags
  private_service_connection {
    name                           = var.name
    private_connection_resource_id = var.private_resource_id
    subresource_names              = var.subresources
    is_manual_connection           = false
  }
  private_dns_zone_group {
    name                 = "service"
    private_dns_zone_ids = [var.dns_zone_id]
  }
}
output "id" { value = azurerm_private_endpoint.this.id }
