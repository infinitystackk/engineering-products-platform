variable "region" {
  description = "AWS region for this production stack."
  type        = string
  default     = "ap-south-1"
  validation {
    condition     = var.region == "ap-south-1"
    error_message = "This approved milestone deploys only to AWS Mumbai (ap-south-1)."
  }
}

variable "name" {
  description = "Lowercase stack prefix used in resource names."
  type        = string
  default     = "engineering-products"
}

variable "environment" {
  description = "Environment name."
  type        = string
  default     = "production"
  validation {
    condition     = contains(["staging", "production"], var.environment)
    error_message = "Environment must be staging or production."
  }
}

variable "github_repository" {
  description = "Exact OWNER/REPOSITORY allowed to assume deployment roles through GitHub OIDC."
  type        = string
}

variable "budget_email" {
  description = "Owner address for budget notifications. No email is sent until infrastructure is provisioned."
  type        = string
  sensitive   = true
  validation {
    condition     = can(regex("^[^@ ]+@[^@ ]+\\.[^@ ]+$", var.budget_email))
    error_message = "A valid notification email address is required."
  }
}

variable "api_zip_path" {
  description = "Path to the already built .NET 10 Lambda ZIP."
  type        = string
}

variable "github_access_token" {
  description = "Short-lived GitHub repository token used once to connect Amplify. Never pass it in a saved Terraform plan. The AWS provider documents that it is not persisted in resource state."
  type        = string
  default     = null
  sensitive   = true
}

variable "postgres_engine_version" {
  description = "RDS PostgreSQL engine version selected after checking current ap-south-1 support."
  type        = string
  default     = "16.11"
}

variable "tags" {
  description = "Tags applied to stack resources."
  type        = map(string)
  default = {
    Application = "engineering-products-platform"
    ManagedBy   = "terraform"
  }
}
