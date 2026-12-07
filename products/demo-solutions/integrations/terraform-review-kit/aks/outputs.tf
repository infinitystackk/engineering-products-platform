output "cluster_name" {
  value = azurerm_kubernetes_cluster.cluster.name
}
output "workload_client_id" {
  value = azurerm_user_assigned_identity.workload.client_id
}
output "registry_login_server" {
  value = data.azurerm_container_registry.registry.login_server
}
