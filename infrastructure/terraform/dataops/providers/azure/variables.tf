variable "resource_group_name" {
  type = string
}
variable "location" {
  type = string
}
variable "storage_account_name" {
  type = string
  validation {
    condition     = can(regex("^[a-z0-9]{3,24}$", var.storage_account_name))
    error_message = "Storage account name must be 3-24 lowercase alphanumeric characters."
  }
}
variable "data_factory_name" {
  type = string
}
variable "container_name" {
  type    = string
  default = "datalake"
}
variable "identity_name" {
  type = string
}
variable "oidc_issuer" {
  type = string
}
variable "oidc_subject" {
  type = string
  validation {
    condition     = !strcontains(var.oidc_subject, "*")
    error_message = "OIDC subject must be exact and cannot contain wildcards."
  }
}
variable "oidc_audience" {
  type    = string
  default = "api://AzureADTokenExchange"
}
variable "tags" {
  type    = map(string)
  default = {}
}
