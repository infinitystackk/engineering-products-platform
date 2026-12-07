variable "subscription_id" {
  description = "Customer-owned Azure subscription UUID."
  type        = string
  validation {
    condition     = can(regex("^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$", var.subscription_id))
    error_message = "Supply an Azure subscription UUID."
  }
}

variable "tenant_id" {
  description = "Customer-owned Entra tenant UUID."
  type        = string
  validation {
    condition     = can(regex("^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$", var.tenant_id))
    error_message = "Supply an Entra tenant UUID."
  }
}

variable "environment" {
  type = string
  validation {
    condition     = contains(["dev", "test", "staging", "prod"], var.environment)
    error_message = "Select dev, test, staging, or prod."
  }
}

variable "location" {
  description = "Azure location. Check service and SKU availability for the selected region."
  type        = string
}

variable "resource_group_name" {
  description = "Existing, environment-scoped resource group. This stack never creates or deletes it."
  type        = string
}

variable "name_prefix" {
  type        = string
  description = "Naming prefix for environment resources other than globally unique services."
  validation {
    condition     = can(regex("^[a-z][a-z0-9-]{2,19}[a-z0-9]$", var.name_prefix))
    error_message = "Use a lower-case 4–21 character prefix beginning with a letter and ending with a letter or digit."
  }
}

variable "address_space" {
  description = "One or more non-overlapping IPv4 VNet ranges, including all configured subnets."
  type        = list(string)
  validation {
    condition     = length(var.address_space) > 0 && alltrue([for cidr in var.address_space : can(cidrnetmask(cidr))])
    error_message = "Supply at least one IPv4 VNet CIDR."
  }
}

variable "subnets" {
  description = "Subnet address ranges and optional NAT or route-table associations. private_endpoints is mandatory."
  type = map(object({
    address_prefixes      = list(string)
    nat_enabled           = optional(bool, false)
    associate_route_table = optional(bool, false)
    delegation = optional(object({
      service = string
      actions = list(string)
    }))
  }))
  validation {
    condition = contains(keys(var.subnets), "private_endpoints") && alltrue([
      for subnet in values(var.subnets) : length(subnet.address_prefixes) > 0 && alltrue([
        for cidr in subnet.address_prefixes : can(cidrnetmask(cidr))
      ])
    ])
    error_message = "A private_endpoints subnet and valid IPv4 ranges for all subnets are required."
  }
  validation {
    condition     = try(var.subnets.private_endpoints.delegation, null) == null
    error_message = "The private_endpoints subnet must not be delegated to another Azure service."
  }
}

variable "enable_nat_gateway" {
  description = "Provision metered NAT and a public egress IP address for explicitly opted-in subnets."
  type        = bool
  default     = false
}

variable "storage_account_name" {
  description = "Globally unique artifact storage name. Never use the Terraform state account."
  type        = string
  validation {
    condition     = can(regex("^[a-z0-9]{3,24}$", var.storage_account_name))
    error_message = "Use 3–24 lower-case letters or digits."
  }
}

variable "key_vault_name" {
  description = "Globally unique private Key Vault name."
  type        = string
  validation {
    condition     = can(regex("^[a-z][a-z0-9-]{1,22}[a-z0-9]$", var.key_vault_name)) && !strcontains(var.key_vault_name, "--")
    error_message = "Use 3–24 lower-case letters, digits, or nonconsecutive hyphens, starting with a letter."
  }
}

variable "logs_workspace_name" {
  description = "Azure Monitor Log Analytics workspace name."
  type        = string
}

variable "logs_daily_quota_gb" {
  description = "Metered daily Log Analytics ingestion cap. Check impact on alerting before changing."
  type        = number
  default     = 1
  validation {
    condition     = var.logs_daily_quota_gb > 0
    error_message = "Set a positive Log Analytics ingestion cap."
  }
}

variable "private_dns_zone_ids" {
  description = "Optional existing centrally managed private DNS zone IDs keyed by blob/vault. Their links remain customer-owned."
  type        = map(string)
  default     = {}
  validation {
    condition     = alltrue([for key in keys(var.private_dns_zone_ids) : contains(["blob", "vault"], key)])
    error_message = "Only blob and vault private DNS zone overrides are supported."
  }
}

variable "workload_secret_names" {
  description = "Existing or separately populated secret names this identity may read. Terraform never reads secret values."
  type        = set(string)
  default     = []
  validation {
    condition     = alltrue([for name in var.workload_secret_names : can(regex("^[a-zA-Z0-9-]{1,127}$", name))])
    error_message = "Use valid Key Vault secret names."
  }
}

variable "tags" {
  description = "Customer cost/ownership tags. Reserved environment and managed_by tags are enforced."
  type        = map(string)
  default     = {}
}
