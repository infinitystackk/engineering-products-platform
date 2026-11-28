variable "api_digest" {
  type = string
  validation {
    condition     = can(regex("^sha256:[a-f0-9]{64}$", var.api_digest))
    error_message = "Use an immutable API image digest."
  }
}

data "azurerm_user_assigned_identity" "migration" {
  name                = "${var.name_prefix}-migration"
  resource_group_name = var.resource_group
}

resource "azurerm_container_app_job" "migration" {
  tags                         = var.tags
  name                         = "${var.name_prefix}-migrate"
  resource_group_name          = var.resource_group
  location                     = data.azurerm_container_app_environment.marketplace.location
  container_app_environment_id = data.azurerm_container_app_environment.marketplace.id
  replica_timeout_in_seconds   = 600
  replica_retry_limit          = 0

  manual_trigger_config {
    parallelism              = 1
    replica_completion_count = 1
  }

  identity {
    type         = "UserAssigned"
    identity_ids = [data.azurerm_user_assigned_identity.migration.id]
  }

  registry {
    server   = data.azurerm_container_registry.marketplace.login_server
    identity = data.azurerm_user_assigned_identity.migration.id
  }

  secret {
    name                = "postgres"
    identity            = data.azurerm_user_assigned_identity.migration.id
    key_vault_secret_id = "${trimsuffix(data.azurerm_key_vault.marketplace.vault_uri, "/")}/secrets/migration-postgres"
  }

  template {
    container {
      name   = "migration"
      image  = "${data.azurerm_container_registry.marketplace.login_server}/marketplace/api@${var.api_digest}"
      cpu    = 0.5
      memory = "1Gi"
      args   = ["--migrate-database"]

      env {
        name        = "ConnectionStrings__Postgres"
        secret_name = "postgres"
      }
    }
  }
}

output "job_id" {
  value = azurerm_container_app_job.migration.id
}
