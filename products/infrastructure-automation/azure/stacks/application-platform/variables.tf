variable "environment" {
  type = string
  validation {
    condition     = contains(["dev", "test", "staging", "prod"], var.environment)
    error_message = "Choose a supported deployment environment."
  }
}
variable "subscription_id" { type = string }
variable "tenant_id" { type = string }
variable "resource_group_name" { type = string }
variable "location" { type = string }
variable "web_app_name" { type = string }
variable "sku_name" {
  type = string
}
variable "integration_subnet_id" { type = string }
variable "private_endpoint_subnet_id" { type = string }
variable "secret_resource_id" {
  type = string
  validation {
    condition     = can(regex("(?i)/providers/Microsoft.KeyVault/vaults/[^/]+/secrets/[^/]+$", var.secret_resource_id))
    error_message = "The workload role must target a single Key Vault secret."
  }
}
variable "secret_uri" {
  type = string
  validation {
    condition     = can(regex("^https://[a-z0-9-]+[.]vault[.]azure[.]net/secrets/[A-Za-z0-9-]+(/[a-z0-9]+)?$", var.secret_uri))
    error_message = "Supply a public Azure Key Vault secret URI without a query string."
  }
}
variable "web_dns_zone_id" {
  type = string
  validation {
    condition     = endswith(var.web_dns_zone_id, "/privateDnsZones/privatelink.azurewebsites.net")
    error_message = "Provide the linked App Service private DNS zone."
  }
}
variable "dotnet_version" {
  type    = string
  default = "8.0"
}
variable "health_check_path" {
  type    = string
  default = "/health/ready"
}
variable "tags" {
  type    = map(string)
  default = {}
}
