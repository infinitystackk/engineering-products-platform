output "network_id" {
  description = "Azure virtual network resource ID."
  value       = azurerm_virtual_network.this.id
}

output "subnet_ids" {
  description = "Azure subnet resource IDs."
  value       = azurerm_subnet.this[*].id
}
