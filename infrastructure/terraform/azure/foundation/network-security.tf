variable "database_operator_cidrs" {
  type        = list(string)
  default     = []
  description = "Approved private operator network ranges routed to PostgreSQL."
  validation {
    condition = alltrue([
      for range in var.database_operator_cidrs :
      can(cidrhost(range, 0)) && !endswith(range, "/0")
    ])
    error_message = "Use explicit operator CIDRs narrower than /0."
  }
}

# Retain the legacy NSG for reconciliation. AKS uses a separate node subnet,
# so the existing Container Apps subnet must not gain a new association.
resource "azurerm_network_security_group" "legacy_apps" {
  name                = "${local.prefix}-apps-nsg"
  resource_group_name = local.group.name
  location            = var.location
  tags                = var.tags

  lifecycle {
    prevent_destroy = true
  }
}

module "subnet_security" {
  for_each            = { database = azurerm_subnet.workload["database"] }
  source              = "../modules/subnet-security"
  name                = "${local.prefix}-${each.key}-nsg"
  location            = var.location
  resource_group_name = local.group.name
  tags                = var.tags
  subnet_id           = each.value.id
  postgres_access = {
    destination = var.database_cidr
    sources     = distinct(concat([var.apps_cidr, var.database_cidr], var.aks_node_cidr == null ? [] : [var.aks_node_cidr], var.database_operator_cidrs))
  }
}
