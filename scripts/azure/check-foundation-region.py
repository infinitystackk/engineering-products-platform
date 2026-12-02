"""Read regional ARM catalogs using the workflow's existing OIDC session."""
import json
import os
import subprocess
import sys
from decimal import Decimal, InvalidOperation
import re

REGIONAL_TYPES = {
    "Microsoft.App": ("managedEnvironments",),
    "Microsoft.DBforPostgreSQL": ("flexibleServers",),
    "Microsoft.ContainerRegistry": ("registries",),
    "Microsoft.Storage": ("storageAccounts",),
    "Microsoft.KeyVault": ("vaults",),
    "Microsoft.Network": ("virtualNetworks", "privateEndpoints", "networkSecurityGroups"),
    "Microsoft.ManagedIdentity": ("userAssignedIdentities",),
    "Microsoft.OperationalInsights": ("workspaces",),
}


def azure_json(*args):
    result = subprocess.run(
        ["az", *args, "--only-show-errors", "-o", "json"], capture_output=True, text=True, check=False
    )
    if result.returncode:
        raise SystemExit(f"Azure catalog read failed: {' '.join(args[:2])}.")
    return json.loads(result.stdout)


def normalize(name):
    return "".join(name.lower().split())


def main():
    regions = {normalize(item["displayName"]): item["name"]
               for item in azure_json("account", "list-locations")}
    common = set(regions.values())
    core = set(common)
    unregistered = []
    catalog = dict(REGIONAL_TYPES)
    if "--aks" in sys.argv:
        del catalog["Microsoft.App"]
        catalog["Microsoft.ContainerService"] = ("managedClusters",)
    for namespace, types in (*catalog.items(), ("Microsoft.Insights", ()), ("Microsoft.Consumption", ())):
        provider = azure_json("provider", "show", "--namespace", namespace)
        if provider["registrationState"] != "Registered":
            unregistered.append(namespace)
            print(f"{namespace} registration: {provider['registrationState']}", flush=True)
        resource_types = {resource["resourceType"].lower(): resource for resource in provider["resourceTypes"]}
        for resource_type in types:
            names = resource_types.get(resource_type.lower(), {}).get("locations") or []
            available = {regions[normalize(name)] for name in names if normalize(name) in regions}
            common &= available
            if namespace in ("Microsoft.App", "Microsoft.ContainerService", "Microsoft.DBforPostgreSQL"):
                core &= available
    print("Core common regions: " + ", ".join(sorted(core)), flush=True)
    print("Foundation regional service intersection: " + ", ".join(sorted(common)), flush=True)

    if "--verify" not in sys.argv:
        return

    location = os.environ["TF_VAR_location"]
    passed = location in common and not unregistered
    print(f"Foundation resource types advertised in {location}: {location in common}", flush=True)
    if location in common:
        subscription = os.environ["ARM_SUBSCRIPTION_ID"]
        storage = azure_json(
            "rest", "--method", "get", "--url",
            f"https://management.azure.com/subscriptions/{subscription}/providers/Microsoft.Storage/skus?api-version=2023-05-01",
        )
        zrs = any(sku["name"] == "Standard_ZRS" and sku["kind"] == "StorageV2"
                  and location in {normalize(name) for name in sku.get("locations", [])}
                  and not any(restriction["type"] == "location"
                              and location in {normalize(name) for name in restriction.get("values", [])}
                              for restriction in sku.get("restrictions", []))
                  for sku in storage["value"])
        print(f"Standard_ZRS StorageV2 supported: {zrs}", flush=True)
        consumption = True
        if "--aks" not in sys.argv:
            profiles = azure_json("containerapp", "env", "workload-profile", "list-supported", "-l", location)
            consumption = any(item.get("name", "").lower() == "consumption"
                              or item.get("properties", {}).get("category", "").lower() == "consumption"
                              for item in profiles)
            print(f"Container Apps Consumption profile supported: {consumption}", flush=True)
        capabilities = azure_json("postgres", "flexible-server", "list-skus", "-l", location)
        tiers = {"Burstable": "B", "GeneralPurpose": "GP", "MemoryOptimized": "MO"}
        skus = {f"{tiers[edition['name']]}_{sku['name']}"
                for capability in capabilities for edition in capability.get("supportedServerEditions", [])
                if edition["name"] in tiers for sku in edition.get("supportedServerSkus", [])
                if sku.get("status") not in ("Disabled", "Restricted", "Unavailable")}
        configured = os.environ.get("TF_VAR_database_sku", "")
        sku_ok = configured in skus
        print(f"Configured AzureRM PostgreSQL SKU advertised: {sku_ok}", flush=True)
        if not sku_ok:
            print("Advertised Burstable AzureRM SKU examples: " + ", ".join(sorted(s for s in skus if s.startswith("B_"))),
                  flush=True)
        passed = passed and zrs and consumption
        if os.environ.get("OPERATION") != "preflight":
            passed = passed and sku_ok
    if os.environ.get("OPERATION") != "preflight":
        raw_budget = os.environ.get("TF_VAR_monthly_budget", "")
        try:
            budget_ok = bool(re.fullmatch(r"[0-9]+(?:\.[0-9]+)?", raw_budget)) and Decimal(raw_budget) > 0
        except InvalidOperation:
            budget_ok = False
        if not budget_ok:
            print("AZURE_MONTHLY_BUDGET must be a positive plain number in the billing currency.", flush=True)
        passed = passed and budget_ok
    if not passed:
        raise SystemExit("Foundation region or input prerequisites failed. Remote Terraform initialization is blocked.")



if __name__ == "__main__":
    main()
