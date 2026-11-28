"""Read regional ARM catalogs using the workflow's existing OIDC session."""
import json
import os
import subprocess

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
    for namespace, types in REGIONAL_TYPES.items():
        provider = azure_json("provider", "show", "--namespace", namespace)
        if provider["registrationState"] != "Registered":
            print(f"{namespace} registration: {provider['registrationState']}", flush=True)
        resource_types = {resource["resourceType"].lower(): resource for resource in provider["resourceTypes"]}
        for resource_type in types:
            names = resource_types.get(resource_type.lower(), {}).get("locations") or []
            available = {regions[normalize(name)] for name in names if normalize(name) in regions}
            common &= available
            if namespace in ("Microsoft.App", "Microsoft.DBforPostgreSQL"):
                core &= available
    print("Core common regions: " + ", ".join(sorted(core)), flush=True)
    print("Foundation regional service intersection: " + ", ".join(sorted(common)), flush=True)


if __name__ == "__main__":
    main()
