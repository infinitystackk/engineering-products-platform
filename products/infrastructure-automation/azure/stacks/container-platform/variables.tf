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
    condition     = contains(["dev", "test", "staging", "prod"], var.environment)
    error_message = "Select dev, test, staging or prod."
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

variable "subscription_id" {
  type = string
}
variable "tenant_id" {
  type = string
}
variable "existing_node_subnet_id" {
  type    = string
  default = null
  validation {
    condition = var.existing_node_subnet_id == null ? true : can(regex(
      "(?i)^/subscriptions/[^/]+/resourceGroups/[^/]+/providers/Microsoft.Network/virtualNetworks/[^/]+/subnets/[^/]+$",
      var.existing_node_subnet_id
    ))
    error_message = "Specify the full ARM ID of the approved AKS node subnet."
  }
}

variable "private_registry" {
  description = "Use null to reuse an existing registry. Explicit configuration creates paid Premium ACR."
  type = object({
    endpoint_subnet_id = string
    dns_zone_id        = string
  })
  default = null
  validation {
    condition     = var.private_registry == null ? true : endswith(var.private_registry.dns_zone_id, "/privateDnsZones/privatelink.azurecr.io")
    error_message = "Provide the linked ACR private DNS zone."
  }
}
