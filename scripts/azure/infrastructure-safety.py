"""Enforce Azure plan, inventory and cleanup boundaries without printing state."""
import json
import os
from pathlib import Path
import re
import subprocess
import sys


FOUNDATION_CREATES = {
    "azurerm_virtual_network.marketplace",
    "azurerm_subnet.workload",
    "azurerm_subnet.private_endpoints",
    "azurerm_private_dns_zone.postgres",
    "azurerm_private_dns_zone.workload",
    "azurerm_private_dns_zone_virtual_network_link.postgres",
    "azurerm_private_dns_zone_virtual_network_link.workload",
    "azurerm_private_endpoint.workload",
    "azurerm_postgresql_flexible_server.marketplace",
    "azurerm_postgresql_flexible_server_database.marketplace",
    "azurerm_log_analytics_workspace.marketplace",
    "azurerm_container_app_environment.marketplace",
    "azurerm_container_registry.marketplace",
    "azurerm_storage_account.artifacts",
    "azurerm_storage_container.artifacts",
    "azurerm_key_vault.marketplace",
    "azurerm_user_assigned_identity.workload",
    "azurerm_role_assignment.registry_pull",
    "azurerm_role_assignment.registry_push",
    "azurerm_role_assignment.runtime_secrets",
    "azurerm_role_assignment.publisher_quarantine",
    "azurerm_role_assignment.publisher_published",
    "azurerm_role_assignment.api_published",
    "azurerm_monitor_action_group.operators",
    "azurerm_monitor_metric_alert.database_cpu",
    "azurerm_monitor_diagnostic_setting.artifact_access",
    "azurerm_monitor_diagnostic_setting.artifact_queue",
    "azurerm_monitor_diagnostic_setting.vault_audit",
    "azurerm_consumption_budget_resource_group.marketplace",
    "module.private_endpoint_security.azurerm_network_security_group.subnet",
    "module.private_endpoint_security.azurerm_subnet_network_security_group_association.subnet",
    "module.subnet_security.azurerm_network_security_group.subnet",
    "module.subnet_security.azurerm_network_security_rule.postgres",
    "module.subnet_security.azurerm_subnet_network_security_group_association.subnet",
}
AKS_FOUNDATION_CREATES = {
    "azurerm_subnet.aks",
    "azurerm_user_assigned_identity.aks_control_plane",
    "azurerm_role_assignment.aks_network",
    "azurerm_kubernetes_cluster.marketplace",
    "azurerm_public_ip.aks_ingress",
    "azurerm_role_assignment.aks_ingress_ip",
    "azurerm_role_assignment.aks_registry_pull",
    "azurerm_federated_identity_credential.aks_workload",
}
SUBNET_ASSOCIATION = "azurerm_subnet_network_security_group_association"
ARM_STATUS_TYPES = {
    "azurerm_virtual_network", "azurerm_postgresql_flexible_server", "azurerm_container_app_environment",
    "azurerm_storage_account", "azurerm_key_vault", "azurerm_container_registry", "azurerm_private_endpoint",
}
TEMPORARY_TYPE = "azurerm_container_app_job"
TEMPORARY_ADDRESS = "azurerm_container_app_job.migration"
CLEANUP_OPERATIONS = {"cleanup", "cleanup-plan"}


def read_json(path):
    return json.loads(Path(path).read_text())


def resources(module):
    for item in module.get("resources", []):
        if item.get("mode") == "managed":
            yield item
    for child in module.get("child_modules", []):
        yield from resources(child)


def current_resources(show):
    return {r["address"]: r for r in resources(show.get("values", {}).get("root_module", {}))}


def changes(plan):
    return [r for r in plan.get("resource_changes", []) if r["change"]["actions"] not in (["no-op"], ["read"])]


def reject(message):
    raise SystemExit(message)


def manual_job(resource):
    value = resource or {}
    return bool(value.get("manual_trigger_config")) and not (
        value.get("schedule_trigger_config") or value.get("event_trigger_config")
    )


def validate_resource_id(resource):
    prefix = (
        f"/subscriptions/{os.environ['ARM_SUBSCRIPTION_ID']}/"
        f"resourceGroups/{os.environ['TF_VAR_resource_group']}/providers/"
    )
    identifier = resource.get("id", "")
    if not isinstance(identifier, str) or not identifier.lower().startswith(prefix.lower()):
        reject(f"Unexpected Azure scope for {resource['address']}.")
    if resource["type"] == TEMPORARY_TYPE and not re.fullmatch(
        re.escape(prefix) + r"Microsoft\.App/jobs/[a-z0-9-]+", identifier, re.IGNORECASE
    ):
        reject(f"Unexpected Azure job ID for {resource['address']}.")


def azure_verify(resource, *, absent=False):
    validate_resource_id(resource)
    check = subprocess.run(
        ["az", "resource", "show", "--ids", resource["id"], "--query",
         "{id:id,location:location,provisioning:properties.provisioningState}", "-o", "json"],
        text=True, capture_output=True, check=False,
    )
    if absent:
        if check.returncode and re.search(r"\b(ResourceNotFound|ResourceGroupNotFound)\b", check.stderr):
            return
        reject(f"Could not independently confirm Azure deletion of {resource['address']}.")
    if check.returncode:
        reject(f"Azure verification failed for {resource['address']}; preserve resources for diagnosis.")
    result = json.loads(check.stdout)
    region = result.get("location")
    if (result.get("id", "").lower() != resource["id"].lower()
            or (region and "".join(region.lower().split()) not in ("global", os.environ["TF_VAR_location"]))
            or result.get("provisioning") not in (None, "Succeeded")
            or (resource["type"] == TEMPORARY_TYPE and result.get("provisioning") != "Succeeded")):
        reject(f"Unexpected Azure resource status for {resource['address']}; preserve resources for diagnosis.")


def cleanup_context(record, state):
    meta = {
        "run": os.environ["CREATION_RUN"],
        "commit": os.environ["GITHUB_SHA"],
        "stack": os.environ["STACK"],
        "lineage": os.environ["EXPECTED_STATE_LINEAGE"],
        "subscription": os.environ["ARM_SUBSCRIPTION_ID"],
    }
    if any(record.get(key) != val for key, val in meta.items()):
        reject("Cleanup record does not belong to the selected run, commit, state, and subscription.")
    entries = record.get("resources")
    if not isinstance(entries, list) or len(entries) != 1:
        reject("Expected one explicitly temporary job in a verified cleanup record.")
    entry = entries[0]
    if entry.get("address") != TEMPORARY_ADDRESS or entry.get("type") != TEMPORARY_TYPE:
        reject("Cleanup record refers to a resource outside the temporary job allowlist.")
    validate_resource_id(entry)
    if int(os.environ["EXPECTED_STATE_SERIAL"]) < record["serial"]:
        reject("Cleanup state predates the applied state.")
    existing = current_resources(state).get(entry["address"])
    if existing is None:
        azure_verify(entry, absent=True)
        return []
    if existing["values"].get("id") != entry["id"] or not manual_job(existing["values"]):
        reject("Temporary job identity or trigger changed since verification.")
    azure_verify(entry)
    executions = subprocess.run(
        ["az", "containerapp", "job", "execution", "list", "--name", entry["id"].rsplit("/", 1)[1],
         "--resource-group", os.environ["TF_VAR_resource_group"], "-o", "json"],
        text=True, capture_output=True, check=False,
    )
    if executions.returncode or json.loads(executions.stdout) != []:
        reject("Could not confirm that the temporary job has never been run.")
    return entries


def check_plan(plan, context, operation, stack):
    allowed = {
        "foundation": FOUNDATION_CREATES,
        "migration": {TEMPORARY_ADDRESS},
        "release": set(),
    }[stack]
    if stack == "foundation" and os.environ.get("AKS_FOUNDATION") == "true":
        allowed = (allowed - {"azurerm_container_app_environment.marketplace"}) | AKS_FOUNDATION_CREATES
    different = changes(plan)
    cleanup = operation in CLEANUP_OPERATIONS
    target = {r["address"]: r for r in context} if cleanup else {}
    if plan.get("errored") or plan.get("resource_drift") or (not cleanup and plan.get("complete") is False):
        reject("The plan is incomplete, failed, or contains drift.")
    for r in plan.get("resource_changes", []):
        if r.get("previous_address") or r["change"].get("importing") or r.get("deposed"):
            reject(f"Import, move or deposed object prohibited: {r['address']}.")
    new_subnets = {r.get("index") for r in different
                   if r["address"].startswith("azurerm_subnet.workload[") and r["change"]["actions"] == ["create"]}
    creates_private_subnet = any(
        r["address"] == "azurerm_subnet.private_endpoints" and r["change"]["actions"] == ["create"]
        for r in different
    )
    for r in different:
        c = r["change"]
        address = re.sub(r'\["[^"\\]+"\]', '', r["address"])
        if cleanup:
            entry = target.get(r["address"], {})
            if (c["actions"] != ["delete"] or r["type"] != TEMPORARY_TYPE
                    or (c.get("before") or {}).get("id") != entry.get("id") or not entry):
                reject(f"Unexpected cleanup action on {r['address']}.")
        elif (c["actions"] != ["create"] or address not in allowed
              or (r["type"] == TEMPORARY_TYPE and not manual_job(c.get("after")))):
            reject(f"Action is outside the selected stack's create-only scope: {r['address']}.")
        if not cleanup and r["type"] == SUBNET_ASSOCIATION:
            match = re.fullmatch(r'module\.subnet_security\["(apps|database)"\]\..+', r["address"])
            new_subnet = creates_private_subnet if address.startswith("module.private_endpoint_security.") else (
                match is not None and match[1] in new_subnets
            )
            if not new_subnet:
                reject(f"Cannot attach an NSG to a pre-existing subnet: {r['address']}.")
    if cleanup:
        if {r["address"] for r in different} != set(target):
            reject("Cleanup plan does not delete exactly the verified temporary job.")
    else:
        if context not in ([], [TEMPORARY_ADDRESS]):
            reject("Explicit temporary addresses may select only the manual migration job.")
        if context and not any(r["address"] == TEMPORARY_ADDRESS and r["type"] == TEMPORARY_TYPE for r in different):
            reject("The explicitly temporary job is not a new resource in this plan.")


def verify(plan, context, state, serial, operation):
    current = current_resources(state)
    if operation in CLEANUP_OPERATIONS:
        for item in context:
            if item["address"] in current:
                reject(f"Temporary resource still in Terraform state: {item['address']}.")
            azure_verify(item, absent=True)
        print("Terraform state and Azure both confirm the temporary job is absent.")
        return

    created = {}
    for item in changes(plan):
        address = item["address"]
        state_item = current.get(address)
        if not state_item or state_item["type"] != item["type"]:
            reject(f"Could not confirm created resource {address} in Terraform state.")
        entry = {"address": address, "type": item["type"], "id": state_item["values"].get("id")}
        if item["type"] in ARM_STATUS_TYPES or item["type"] == TEMPORARY_TYPE:
            azure_verify(entry)
        created[address] = entry
        print(f"Verified Azure resource: {address}")
    if context:
        record = {
            "run": os.environ["GITHUB_RUN_ID"], "commit": os.environ["GITHUB_SHA"],
            "stack": os.environ["STACK"], "lineage": serial["lineage"], "serial": serial["serial"],
            "subscription": os.environ["ARM_SUBSCRIPTION_ID"],
            "resources": [created[address] for address in context],
        }
        (Path(os.environ["RUNNER_TEMP"]) / "verified-cleanup.json").write_text(json.dumps(record))
        with open(os.environ["GITHUB_OUTPUT"], "a") as output:
            output.write("cleanup_record=true\n")
        print("Temporary job verified. Publish the cleanup record and review a cleanup plan before deletion.")


if __name__ == "__main__":
    command, *paths = sys.argv[1:]
    data = [read_json(path) for path in paths]
    if command == "cleanup-context":
        print(json.dumps(cleanup_context(*data)))
    elif command == "check-plan":
        check_plan(*data, os.environ["OPERATION"], os.environ["STACK"])
    elif command == "verify":
        verify(*data, os.environ["OPERATION"])
    else:
        reject("Unknown infrastructure safety operation.")
