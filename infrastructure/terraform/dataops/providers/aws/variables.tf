variable "region" {
  type = string
}
variable "bucket_name" {
  type = string
  validation {
    condition     = can(regex("^[a-z0-9][a-z0-9.-]{1,61}[a-z0-9]$", var.bucket_name))
    error_message = "bucket_name must be a valid globally unique S3 bucket name."
  }
}
variable "glue_database_name" {
  type = string
  validation {
    condition     = can(regex("^[a-z0-9_]{1,255}$", var.glue_database_name))
    error_message = "glue_database_name must use lowercase letters, numbers and underscores."
  }
}
variable "oidc_provider_arn" {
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
  default = "sts.amazonaws.com"
}
variable "tags" {
  type    = map(string)
  default = {}
}
