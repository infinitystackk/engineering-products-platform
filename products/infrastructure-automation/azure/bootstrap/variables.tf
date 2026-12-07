variable "subscription_id" { type = string }
variable "tenant_id" { type = string }
variable "location" { type = string }
variable "state_resource_group_name" { type = string }
variable "state_storage_account_name" { type = string }
variable "state_endpoint_subnet_id" { type = string }
variable "state_blob_private_dns_zone_id" { type = string }
variable "tags" {
  type    = map(string)
  default = {}
}
variable "workload_resource_groups" {
  type = map(string)
  validation {
    condition = (
      toset(keys(var.workload_resource_groups)) == toset(["dev", "test", "staging", "prod"]) &&
      length(distinct([for name in values(var.workload_resource_groups) : lower(name)])) == 4
    )
    error_message = "Specify a separate existing resource group for each environment."
  }
}
variable "pipelines" {
  type = map(object({
    environment              = string
    phase                    = string
    issuer                   = optional(string)
    subject                  = optional(string)
    apply_role_definition_id = optional(string)
  }))
  default = {}
  validation {
    condition = alltrue([
      for name, pipeline in var.pipelines :
      can(regex("^[a-z0-9-]{3,50}$", name)) &&
      contains(["dev", "test", "staging", "prod"], pipeline.environment) &&
      contains(["plan", "apply"], pipeline.phase) &&
      (
        (pipeline.issuer == null && pipeline.subject == null) ||
        (pipeline.issuer == "https://token.actions.githubusercontent.com" && can(regex("^repo:[^/]+/[^:]+:environment:[^*]+$", pipeline.subject))) ||
        (can(regex("^https://vstoken[.]dev[.]azure[.]com/[0-9a-f-]{36}$", pipeline.issuer)) && can(regex("^sc://[^/]+/[^/]+/[^*]+$", pipeline.subject))) ||
        (can(regex("^https://login[.]microsoftonline[.]com/[0-9a-f-]{36}/v2[.]0$", pipeline.issuer)) && can(regex("^[^*[:space:]]+$", pipeline.subject)))
      ) &&
      (pipeline.phase == "plan" ? pipeline.apply_role_definition_id == null :
      can(regex("^/subscriptions/[0-9a-f-]{36}/providers/Microsoft.Authorization/roleDefinitions/[0-9a-f-]{36}$", pipeline.apply_role_definition_id)))
    ])
    error_message = "Omit both federation fields while creating an identity, or supply an exact supported binding. Apply identities require an explicitly reviewed custom role ID."
  }
}
