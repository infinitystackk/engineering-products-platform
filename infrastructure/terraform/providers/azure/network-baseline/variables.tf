variable "resource_group_name" {
  description = "Existing resource group for the network."
  type        = string
  nullable    = false
}

variable "location" {
  description = "Azure region."
  type        = string
  nullable    = false
}

variable "name" {
  description = "Stable network name."
  type        = string
  nullable    = false
}

variable "address_space" {
  description = "VNet CIDR ranges."
  type        = list(string)
  default     = ["10.40.0.0/16"]
}

variable "subnet_prefixes" {
  description = "Subnet CIDR ranges."
  type        = list(string)
  default     = ["10.40.1.0/24"]
}

variable "tags" {
  description = "Resource tags."
  type        = map(string)
  default     = {}
}
