variable "project_id" {
  type = string
}
variable "region" {
  type = string
}
variable "bucket_name" {
  type = string
}
variable "dataset_id" {
  type = string
  validation {
    condition     = can(regex("^[A-Za-z0-9_]{1,1024}$", var.dataset_id))
    error_message = "dataset_id must be a valid BigQuery dataset identifier."
  }
}
variable "workload_identity_pool_id" {
  type = string
}
variable "workload_identity_provider_id" {
  type = string
}
variable "service_account_id" {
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
  type = string
}
variable "tags" {
  type    = map(string)
  default = {}
}
