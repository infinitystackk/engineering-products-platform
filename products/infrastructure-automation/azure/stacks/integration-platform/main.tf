variable "messaging" {
  description = "Opt-in private Service Bus Premium and/or Event Hubs Standard. Assign existing managed identity object IDs at entity scope."
  type = object({
    endpoint_subnet_id  = string
    private_dns_zone_id = string
    service_bus = optional(object({
      send_principal_ids    = optional(set(string), [])
      receive_principal_ids = optional(set(string), [])
    }))
    event_hubs = optional(object({
      partitions            = optional(number, 2)
      retention_days        = optional(number, 2)
      send_principal_ids    = optional(set(string), [])
      receive_principal_ids = optional(set(string), [])
    }))
  })
  default = null
  validation {
    condition     = var.messaging == null ? true : var.messaging.service_bus != null || var.messaging.event_hubs != null
    error_message = "Configure at least one messaging service or leave messaging null."
  }
}

locals {
  bus   = try(var.messaging.service_bus, null)
  hub   = try(var.messaging.event_hubs, null)
  buses = local.bus == null ? {} : { primary = local.bus }
  hubs  = local.hub == null ? {} : { primary = local.hub }

  bus_roles = local.bus == null ? {} : merge(
    { for id in local.bus.send_principal_ids : "send:${id}" => { principal_id = id, role = "Azure Service Bus Data Sender" } },
    { for id in local.bus.receive_principal_ids : "receive:${id}" => { principal_id = id, role = "Azure Service Bus Data Receiver" } }
  )
  hub_roles = local.hub == null ? {} : merge(
    { for id in local.hub.send_principal_ids : "send:${id}" => { principal_id = id, role = "Azure Event Hubs Data Sender" } },
    { for id in local.hub.receive_principal_ids : "receive:${id}" => { principal_id = id, role = "Azure Event Hubs Data Receiver" } }
  )
}

resource "azurerm_servicebus_namespace" "this" {
  for_each                      = local.buses
  name                          = "${local.name}-bus"
  location                      = var.location
  resource_group_name           = var.resource_group_name
  sku                           = "Premium"
  capacity                      = 1
  premium_messaging_partitions  = 1
  minimum_tls_version           = "1.2"
  local_auth_enabled            = false
  public_network_access_enabled = false
  tags                          = local.tags

  network_rule_set {
    default_action                = "Deny"
    public_network_access_enabled = false
    trusted_services_allowed      = false
  }
}

resource "azurerm_servicebus_queue" "this" {
  for_each                                = local.buses
  name                                    = "application"
  namespace_id                            = azurerm_servicebus_namespace.this[each.key].id
  dead_lettering_on_message_expiration    = true
  requires_duplicate_detection            = true
  duplicate_detection_history_time_window = "PT10M"
  max_delivery_count                      = 10
}

resource "azurerm_eventhub_namespace" "this" {
  for_each                      = local.hubs
  name                          = "${local.name}-eh"
  location                      = var.location
  resource_group_name           = var.resource_group_name
  sku                           = "Standard"
  capacity                      = 1
  minimum_tls_version           = "1.2"
  local_authentication_enabled  = false
  public_network_access_enabled = false
  tags                          = local.tags

  network_rulesets {
    default_action                 = "Deny"
    public_network_access_enabled  = false
    trusted_service_access_enabled = false
  }
}

resource "azurerm_eventhub" "this" {
  for_each          = local.hubs
  name              = "application"
  namespace_id      = azurerm_eventhub_namespace.this[each.key].id
  partition_count   = each.value.partitions
  message_retention = each.value.retention_days
}

module "namespace_endpoint" {
  for_each = merge(
    { for key, resource in azurerm_servicebus_namespace.this : "sb-${key}" => resource.id },
    { for key, resource in azurerm_eventhub_namespace.this : "eh-${key}" => resource.id },
  )
  source              = "../../modules/private-link"
  name                = "${local.name}-${each.key}-pe"
  location            = var.location
  resource_group_name = var.resource_group_name
  subnet_id           = var.messaging.endpoint_subnet_id
  private_resource_id = each.value
  subresources        = ["namespace"]
  dns_zone_id         = var.messaging.private_dns_zone_id
  tags                = local.tags
}

resource "azurerm_role_assignment" "bus" {
  for_each             = local.bus_roles
  scope                = azurerm_servicebus_queue.this["primary"].id
  role_definition_name = each.value.role
  principal_id         = each.value.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "hub" {
  for_each             = local.hub_roles
  scope                = azurerm_eventhub.this["primary"].id
  role_definition_name = each.value.role
  principal_id         = each.value.principal_id
  principal_type       = "ServicePrincipal"
}

output "service_bus_namespace" { value = try(azurerm_servicebus_namespace.this["primary"].name, null) }
output "event_hubs_namespace" { value = try(azurerm_eventhub_namespace.this["primary"].name, null) }
