variable "project_id" {
  description = "Google Cloud project ID."
  type        = string
  nullable    = false
}

variable "region" {
  description = "Google Cloud region."
  type        = string
  nullable    = false
}

variable "name" {
  description = "Stable VPC name."
  type        = string
  nullable    = false
}

variable "subnet_cidr" {
  description = "Subnet CIDR range."
  type        = string
  default     = "10.60.1.0/24"
}
