variable "subscription_id" {
  type = string
  validation {
    condition     = can(regex("^[a-fA-F0-9]{8}(-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12}$", var.subscription_id))
    error_message = "Supply the selected Azure subscription UUID."
  }
}
variable "tenant_id" {
  type = string
  validation {
    condition     = can(regex("^[a-fA-F0-9]{8}(-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12}$", var.tenant_id))
    error_message = "Supply the selected Azure tenant UUID."
  }
}
variable "environment" {
  type = string
  validation {
    condition     = contains(["dev", "test", "staging", "prod"], var.environment)
    error_message = "Use dev, test, staging, or prod."
  }
}
variable "prefix" {
  description = "Customer-unique lowercase naming prefix."
  type        = string
  validation {
    condition     = can(regex("^[a-z][a-z0-9]{3,15}$", var.prefix))
    error_message = "Use 4 to 16 lowercase alphanumeric characters, starting with a letter."
  }
}
variable "location" { type = string }
variable "resource_group_name" {
  description = "Existing resource group in the selected environment."
  type        = string
}
variable "tags" {
  type    = map(string)
  default = {}
}
locals {
  name = "${var.prefix}-${var.environment}"
  tags = merge(var.tags, { Environment = var.environment, ManagedBy = "Terraform" })
}
