data "azurerm_resource_group" "target" {
  name = var.resource_group_name
}

locals {
  name = "${var.name_prefix}-${var.environment}"
  tags = merge(var.tags, {
    environment = var.environment
    managed_by  = "terraform"
  })
}

module "network" {
  source = "../../modules/foundation/network"

  name                = local.name
  location            = var.location
  resource_group_name = data.azurerm_resource_group.target.name
  address_space       = var.address_space
  subnets             = var.subnets
  enable_nat_gateway  = var.enable_nat_gateway
  tags                = local.tags
}

module "security" {
  source = "../../modules/foundation/security"

  name                       = local.name
  location                   = var.location
  resource_group_name        = data.azurerm_resource_group.target.name
  environment                = var.environment
  tenant_id                  = var.tenant_id
  storage_account_name       = var.storage_account_name
  key_vault_name             = var.key_vault_name
  logs_workspace_name        = var.logs_workspace_name
  logs_daily_quota_gb        = var.logs_daily_quota_gb
  virtual_network_id         = module.network.virtual_network_id
  private_endpoint_subnet_id = module.network.subnet_ids["private_endpoints"]
  private_dns_zone_ids       = var.private_dns_zone_ids
  workload_secret_names      = var.workload_secret_names
  tags                       = local.tags
}
