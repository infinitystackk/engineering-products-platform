"""Validate AKS subnet placement and CIDRs against the visible Azure topology."""
from ipaddress import ip_network
import json
import os
import subprocess


def ipv4(value):
    network = ip_network(value)
    if network.version != 4:
        raise ValueError("AKS launch requires IPv4 CIDRs")
    return network


def check(node, service, pod, vnet, subnets, connected):
    node, service, pod = map(ipv4, (node, service, pod))
    vnet = [ipv4(cidr) for cidr in vnet]
    connected = [ipv4(cidr) for cidr in connected]
    if node.prefixlen > 27 or not any(node.subnet_of(cidr) for cidr in vnet):
        raise ValueError("AKS node subnet requires a /27 or larger range inside the existing VNet")
    if pod.prefixlen > 22:
        raise ValueError("Overlay pod range must fit four /24 blocks for three nodes plus upgrade surge")
    if service.prefixlen > 27 or service.prefixlen < 12:
        raise ValueError("AKS service range must fit between /12 and /27")
    if node.overlaps(service) or node.overlaps(pod) or pod.overlaps(service):
        raise ValueError("AKS node, service and pod ranges overlap")
    if any(node.overlaps(ipv4(cidr)) for cidr in subnets):
        raise ValueError("AKS node subnet overlaps an existing subnet")
    if any(candidate.overlaps(cidr) for candidate in (service, pod) for cidr in vnet + connected):
        raise ValueError("AKS service or pod range overlaps a VNet or connected network")


def azure(*args):
    result = subprocess.run(["az", *args, "--output", "json", "--only-show-errors"],
                            text=True, capture_output=True, check=True, timeout=45)
    return json.loads(result.stdout)


def verify_capacity(region, size):
    catalog = azure("vm", "list-skus", "--location", region, "--size", size, "--all")
    matches = [sku for sku in catalog if sku["name"] == size
               and sku["resourceType"].casefold() == "virtualmachines"]
    if len(matches) != 1:
        raise ValueError("The reviewed AKS node SKU is not uniquely advertised in the region")
    sku = matches[0]
    capabilities = {item["name"]: item["value"] for item in sku["capabilities"]}
    cpu = int(capabilities["vCPUs"])
    if (cpu < 4 or float(capabilities["MemoryGB"]) < 4
            or size.casefold().startswith("standard_b")):
        raise ValueError("Azure VM SKU does not meet AKS system pool requirements")
    if any(item["type"].casefold() == "location" for item in sku.get("restrictions", [])):
        raise ValueError("Azure restricts the AKS node SKU for this subscription and region")
    usage = azure("vm", "list-usage", "--location", region)
    quota = {item["name"]["value"].casefold(): item for item in usage}
    for name in ("cores", sku["family"].casefold()):
        item = quota.get(name)
        if not item or not isinstance(item.get("limit"), int) or not isinstance(item.get("currentValue"), int):
            raise ValueError(f"Azure returned no usable Central India CPU quota for {name}")
        remaining = item["limit"] - item["currentValue"]
        if remaining < 4 * cpu:
            raise ValueError(f"Central India quota for {name} has {remaining} free vCPUs; AKS needs {4 * cpu}")
    print("AKS system node SKU and regional and family CPU quotas verified. Capacity is confirmed at allocation.")


def main():
    env = os.environ
    group, name = env["TF_VAR_resource_group"], f"{env['TF_VAR_name_prefix']}-vnet"
    net = azure("network", "vnet", "show", "--resource-group", group, "--name", name)
    peerings = azure("network", "vnet", "peering", "list", "--resource-group", group, "--vnet-name", name)
    connected = json.loads(env["AKS_CONNECTED_CIDRS"])
    if not isinstance(connected, list) or not all(isinstance(item, str) for item in connected):
        raise ValueError("AKS_CONNECTED_CIDRS must be a reviewed JSON array")
    for peering in peerings:
        prefixes = (peering.get("remoteAddressSpace") or {}).get("addressPrefixes")
        if not prefixes:
            raise ValueError("A VNet peering did not report its remote address ranges")
        connected.extend(prefixes)
    node = env["TF_VAR_aks_node_cidr"]
    subnets = []
    for subnet in net["subnets"]:
        prefixes = subnet.get("addressPrefixes") or [subnet["addressPrefix"]]
        if subnet["name"] == "aks" and prefixes == [node]:
            continue
        subnets.extend(prefixes)
    check(node, env["TF_VAR_aks_service_cidr"], env["TF_VAR_aks_pod_cidr"],
          net["addressSpace"]["addressPrefixes"], subnets, connected)
    print("AKS ranges verified against live subnets, peerings, and supplied connected networks.")
    verify_capacity("centralindia", env.get("TF_VAR_aks_node_vm_size") or "Standard_D4s_v5")


if __name__ == "__main__":
    try:
        main()
    except (subprocess.SubprocessError, KeyError):
        raise SystemExit("Could not read AKS network inputs or Azure topology") from None
    except ValueError as error:
        raise SystemExit(str(error)) from None
