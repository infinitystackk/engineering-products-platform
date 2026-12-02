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


if __name__ == "__main__":
    try:
        main()
    except (subprocess.SubprocessError, KeyError):
        raise SystemExit("Could not read AKS network inputs or Azure topology") from None
    except ValueError as error:
        raise SystemExit(str(error)) from None
