output "storage_account_id" {
  value = azurerm_storage_account.data_lake.id
}
output "storage_account_name" {
  value = azurerm_storage_account.data_lake.name
}
output "container_name" {
  value = azurerm_storage_container.data_lake.name
}
output "data_factory_id" {
  value = azurerm_data_factory.dataops.id
}
output "ci_identity_client_id" {
  value = azurerm_user_assigned_identity.dataops_ci.client_id
}
output "ci_identity_principal_id" {
  value = azurerm_user_assigned_identity.dataops_ci.principal_id
}
