variable "image_digests" {
  type = object({
    api = string
    web = string
  })
  validation {
    condition     = alltrue([for digest in values(var.image_digests) : can(regex("^sha256:[a-f0-9]{64}$", digest))])
    error_message = "Both images must be addressed by immutable SHA-256 digest."
  }
}

locals {
  vault_uri = trimsuffix(data.azurerm_key_vault.marketplace.vault_uri, "/")
}

data "azurerm_user_assigned_identity" "workload" {
  for_each            = toset(["api", "web"])
  name                = "${var.name_prefix}-${each.key}"
  resource_group_name = var.resource_group
}

resource "azurerm_container_app" "api" {
  tags                         = var.tags
  name                         = "${var.name_prefix}-api"
  resource_group_name          = var.resource_group
  container_app_environment_id = data.azurerm_container_app_environment.marketplace.id
  revision_mode                = "Single"

  identity {
    type         = "UserAssigned"
    identity_ids = [data.azurerm_user_assigned_identity.workload["api"].id]
  }

  registry {
    server   = data.azurerm_container_registry.marketplace.login_server
    identity = data.azurerm_user_assigned_identity.workload["api"].id
  }

  dynamic "secret" {
    for_each = toset(["api-postgres", "api-jwt-signing"])
    content {
      name                = secret.value
      identity            = data.azurerm_user_assigned_identity.workload["api"].id
      key_vault_secret_id = "${local.vault_uri}/secrets/${secret.value}"
    }
  }

  ingress {
    external_enabled           = false
    allow_insecure_connections = false
    target_port                = 8080
    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 0
    max_replicas = 3
    container {
      name   = "api"
      image  = "${data.azurerm_container_registry.marketplace.login_server}/marketplace/api@${var.image_digests.api}"
      cpu    = 0.5
      memory = "1Gi"

      env {
        name  = "AllowedHosts"
        value = "${var.name_prefix}-api;${var.name_prefix}-api.internal.${data.azurerm_container_app_environment.marketplace.default_domain}"
      }
      env {
        name        = "ConnectionStrings__Postgres"
        secret_name = "api-postgres"
      }
      env {
        name        = "Authentication__Jwt__SigningKey"
        secret_name = "api-jwt-signing"
      }

      liveness_probe {
        transport = "HTTP"
        port      = 8080
        path      = "/health/live"
        header {
          name  = "Host"
          value = "${var.name_prefix}-api"
        }
      }
      readiness_probe {
        transport = "HTTP"
        port      = 8080
        path      = "/health/ready"
        header {
          name  = "Host"
          value = "${var.name_prefix}-api"
        }
      }
    }
  }
}

resource "azurerm_container_app" "web" {
  tags                         = var.tags
  name                         = "${var.name_prefix}-web"
  resource_group_name          = var.resource_group
  container_app_environment_id = data.azurerm_container_app_environment.marketplace.id
  revision_mode                = "Single"

  identity {
    type         = "UserAssigned"
    identity_ids = [data.azurerm_user_assigned_identity.workload["web"].id]
  }

  registry {
    server   = data.azurerm_container_registry.marketplace.login_server
    identity = data.azurerm_user_assigned_identity.workload["web"].id
  }

  ingress {
    external_enabled           = true
    allow_insecure_connections = false
    target_port                = 3000
    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 0
    max_replicas = 3
    container {
      name   = "web"
      image  = "${data.azurerm_container_registry.marketplace.login_server}/marketplace/web@${var.image_digests.web}"
      cpu    = 0.5
      memory = "1Gi"

      env {
        name  = "PLATFORM_API_URL"
        value = "https://${azurerm_container_app.api.ingress[0].fqdn}"
      }

      readiness_probe {
        transport = "HTTP"
        port      = 3000
        path      = "/api/health/live"
      }
    }
  }
}

output "web_origin" {
  value = "https://${azurerm_container_app.web.ingress[0].fqdn}"
}

output "image_digests" {
  value = var.image_digests
}

data "azurerm_monitor_action_group" "operators" {
  name                = "${var.name_prefix}-operators"
  resource_group_name = var.resource_group
}

resource "azurerm_monitor_metric_alert" "restart" {
  tags                = var.tags
  for_each            = { api = azurerm_container_app.api.id, web = azurerm_container_app.web.id }
  name                = "${var.name_prefix}-${each.key}-restart"
  resource_group_name = var.resource_group
  scopes              = [each.value]
  severity            = 2
  frequency           = "PT5M"
  window_size         = "PT15M"

  criteria {
    metric_namespace = "Microsoft.App/containerapps"
    metric_name      = "RestartCount"
    aggregation      = "Total"
    operator         = "GreaterThan"
    threshold        = 3
  }

  action {
    action_group_id = data.azurerm_monitor_action_group.operators.id
  }
}
