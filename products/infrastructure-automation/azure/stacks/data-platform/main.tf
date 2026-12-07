variable "sql" {
  description = "Optional Azure SQL Database configuration with an existing Entra administrator, endpoint subnet, and privatelink.database.windows.net zone."
  type = object({
    administrator_login     = string
    administrator_object_id = string
    endpoint_subnet_id      = string
    private_dns_zone_id     = string
    sku_name                = string
    max_size_gb             = number
    retention_days          = optional(number, 14)
    geo_backup              = optional(bool, true)
  })
  default = null
}

variable "postgres" {
  description = "Optional Entra-only PostgreSQL configuration. Supply a delegated subnet and existing linked zone ending postgres.database.azure.com."
  type = object({
    administrator_name      = string
    administrator_object_id = string
    administrator_type      = optional(string, "Group")
    delegated_subnet_id     = string
    private_dns_zone_id     = string
    sku_name                = string
    storage_mb              = number
    zone                    = optional(string)
    backup_retention_days   = optional(number, 14)
    geo_redundant_backup    = optional(bool, true)
  })
  default = null
  validation {
    condition     = var.postgres == null ? true : contains(["User", "Group", "ServicePrincipal"], var.postgres.administrator_type)
    error_message = "The PostgreSQL administrator type must be User, Group, or ServicePrincipal."
  }
}

locals {
  sql      = var.sql == null ? {} : { main = var.sql }
  postgres = var.postgres == null ? {} : { main = var.postgres }
}

resource "azurerm_mssql_server" "this" {
  for_each                      = local.sql
  name                          = "${local.name}-sql"
  resource_group_name           = var.resource_group_name
  location                      = var.location
  version                       = "12.0"
  minimum_tls_version           = "1.2"
  public_network_access_enabled = false
  tags                          = local.tags

  azuread_administrator {
    login_username              = each.value.administrator_login
    object_id                   = each.value.administrator_object_id
    tenant_id                   = var.tenant_id
    azuread_authentication_only = true
  }
}

resource "azurerm_mssql_database" "this" {
  for_each                            = local.sql
  name                                = "application"
  server_id                           = azurerm_mssql_server.this[each.key].id
  sku_name                            = each.value.sku_name
  max_size_gb                         = each.value.max_size_gb
  storage_account_type                = each.value.geo_backup ? "Geo" : "Local"
  transparent_data_encryption_enabled = true
  tags                                = local.tags

  short_term_retention_policy {
    retention_days = each.value.retention_days
  }

  lifecycle {
    precondition {
      condition     = var.environment != "prod" || (each.value.geo_backup && each.value.retention_days >= 14)
      error_message = "Production Azure SQL requires geo-redundant backup storage and at least fourteen days of retention."
    }
  }
}

module "sql_endpoint" {
  for_each            = local.sql
  source              = "../../modules/private-link"
  name                = "${local.name}-sql-pe"
  location            = var.location
  resource_group_name = var.resource_group_name
  subnet_id           = each.value.endpoint_subnet_id
  private_resource_id = azurerm_mssql_server.this[each.key].id
  subresources        = ["sqlServer"]
  dns_zone_id         = each.value.private_dns_zone_id
  tags                = local.tags
}

resource "azurerm_postgresql_flexible_server" "this" {
  for_each                      = local.postgres
  name                          = "${local.name}-pg"
  resource_group_name           = var.resource_group_name
  location                      = var.location
  version                       = "16"
  sku_name                      = each.value.sku_name
  storage_mb                    = each.value.storage_mb
  zone                          = each.value.zone
  delegated_subnet_id           = each.value.delegated_subnet_id
  private_dns_zone_id           = each.value.private_dns_zone_id
  public_network_access_enabled = false
  backup_retention_days         = each.value.backup_retention_days
  geo_redundant_backup_enabled  = each.value.geo_redundant_backup
  tags                          = local.tags

  authentication {
    active_directory_auth_enabled = true
    password_auth_enabled         = false
    tenant_id                     = var.tenant_id
  }

  dynamic "high_availability" {
    for_each = var.environment == "prod" ? [1] : []
    content {
      mode = "ZoneRedundant"
    }
  }

  lifecycle {
    precondition {
      condition     = var.environment != "prod" || (each.value.geo_redundant_backup && each.value.backup_retention_days >= 14 && each.value.zone != null && !startswith(each.value.sku_name, "B_"))
      error_message = "Production PostgreSQL needs a zone, a non-Burstable SKU, geo-redundant backups, and at least fourteen days of retention."
    }
  }
}

resource "azurerm_postgresql_flexible_server_active_directory_administrator" "this" {
  for_each            = local.postgres
  server_name         = azurerm_postgresql_flexible_server.this[each.key].name
  resource_group_name = var.resource_group_name
  tenant_id           = var.tenant_id
  object_id           = each.value.administrator_object_id
  principal_name      = each.value.administrator_name
  principal_type      = each.value.administrator_type
}

resource "azurerm_postgresql_flexible_server_database" "this" {
  for_each  = local.postgres
  name      = "application"
  server_id = azurerm_postgresql_flexible_server.this[each.key].id
  collation = "en_US.utf8"
  charset   = "UTF8"
}

output "sql_fqdn" { value = try(azurerm_mssql_server.this["main"].fully_qualified_domain_name, null) }
output "postgres_fqdn" { value = try(azurerm_postgresql_flexible_server.this["main"].fqdn, null) }
