variable "region" {
  description = "AWS region."
  type        = string
  nullable    = false
}

variable "name" {
  description = "Stable VPC name."
  type        = string
  nullable    = false
}

variable "cidr_block" {
  description = "VPC CIDR range."
  type        = string
  default     = "10.50.0.0/16"
}

variable "subnet_cidr" {
  description = "Subnet CIDR range."
  type        = string
  default     = "10.50.1.0/24"
}

variable "tags" {
  description = "Resource tags."
  type        = map(string)
  default     = {}
}
