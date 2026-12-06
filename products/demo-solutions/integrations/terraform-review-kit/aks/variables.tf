variable "resource_group" { type = string }
variable "prefix" {
  type = string
  validation {
    condition     = can(regex("^[a-z][a-z0-9-]{2,20}[a-z0-9]$", var.prefix))
    error_message = "Use 4–22 lowercase letters, digits or hyphens."
  }
}
variable "location" { type = string }
variable "environment" {
  type = string
  validation {
    condition     = contains(["development", "test", "staging", "production"], var.environment)
    error_message = "Select development, test, staging or production."
  }
}
variable "node_sku" { type = string }
variable "min_nodes" { type = number }
variable "max_nodes" { type = number }
variable "private_cluster" {
  type    = bool
  default = true
}
variable "api_authorized_cidrs" {
  type    = list(string)
  default = []
}
variable "vnet_cidr" { type = string }
variable "node_cidr" { type = string }
variable "pod_cidr" { type = string }
variable "service_cidr" { type = string }
variable "registry_name" { type = string }
variable "registry_resource_group" { type = string }
variable "vault_secret_scope" {
  type = string
  validation {
    condition     = can(regex("(?i)^/subscriptions/[^/]+/resourceGroups/[^/]+/providers/Microsoft.KeyVault/vaults/[^/]+/secrets/[^/]+$", var.vault_secret_scope))
    error_message = "Supply an existing single Key Vault secret ARM scope."
  }
}
variable "workload_namespace" { type = string }
variable "workload_service_account" { type = string }
variable "log_analytics_workspace_id" {
  type    = string
  default = null
}
variable "tags" {
  type    = map(string)
  default = {}
}

variable "workload_pool" {
  type = object({
    vm_size   = string
    min_nodes = number
    max_nodes = number
  })
  default = null
}
