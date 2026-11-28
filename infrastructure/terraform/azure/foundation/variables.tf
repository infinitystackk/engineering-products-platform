variable "name_prefix" {
  type = string
  validation {
    condition     = can(regex("^[a-z][a-z0-9]{5,10}$", var.name_prefix))
    error_message = "Use 6–11 lowercase letters and digits, starting with a letter."
  }
}

variable "network_cidr" { type = string }
variable "apps_cidr" { type = string }
variable "database_cidr" { type = string }
variable "deployment_principal_id" { type = string }
variable "secret_operator_group" { type = string }
variable "database_admin_login" { type = string }
variable "database_sku" { type = string }
variable "alert_email" { type = string }

variable "database_admin_password" {
  type      = string
  sensitive = true
  ephemeral = true
}

variable "database_password_version" {
  type = number
}

variable "location" {
  type    = string
  default = "centralindia"
  validation {
    condition     = var.location == "centralindia"
    error_message = "The reviewed production target is Central India."
  }
}

variable "monthly_budget" {
  type        = number
  description = "Approved monthly budget in the subscription billing currency."
  validation {
    condition     = var.monthly_budget > 0
    error_message = "Set an approved monthly budget greater than zero."
  }
}

variable "budget_start_date" {
  type        = string
  description = "First day of the approved starting month in UTC, e.g. YYYY-MM-01T00:00:00Z."
  validation {
    condition     = can(regex("^[0-9]{4}-(0[1-9]|1[0-2])-01T00:00:00Z$", var.budget_start_date))
    error_message = "Use the first day of the starting month at midnight UTC."
  }
}

variable "tags" {
  type = map(string)
  default = {
    application = "engineering-products-platform"
    environment = "production"
  }
}
