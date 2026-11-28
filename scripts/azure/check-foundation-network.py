"""Validate the configured foundation ranges and compare visible Azure VNets."""
from ipaddress import ip_network
import json
import os
import subprocess

network_variables = {
    "network_cidr": 0,
    "apps_cidr": 27,
    "database_cidr": 28,
    "private_endpoint_cidr": 28,
}

ranges = {}
for name, minimum in network_variables.items():
    try:
        network = ip_network(os.environ[f"TF_VAR_{name}"])
    except (KeyError, ValueError):
        raise SystemExit(f"Invalid or missing foundation setting: {name}") from None
    if network.version != 4 or (minimum and network.prefixlen > minimum):
        raise SystemExit(f"Invalid IPv4 network size: {name}")
    ranges[name] = network

vnet = ranges.pop("network_cidr")
subnets = list(ranges.values())
if not all(subnet.subnet_of(vnet) for subnet in subnets):
    raise SystemExit("A foundation subnet falls outside the configured virtual network.")
if any(subnet.overlaps(other) for i, subnet in enumerate(subnets) for other in subnets[i + 1:]):
    raise SystemExit("The configured foundation subnets overlap.")
print("Configured foundation subnet sizes, containment and non-overlap verified.", flush=True)

result = subprocess.run(
    ["az", "network", "vnet", "list", "--query", "[].{name:name,group:resourceGroup,prefixes:addressSpace.addressPrefixes}",
     "--only-show-errors", "-o", "json"],
    text=True, capture_output=True, check=False,
)
if result.returncode:
    raise SystemExit("Azure virtual network inventory could not be read.")
existing = json.loads(result.stdout)
target = (os.environ["TF_VAR_resource_group"].lower(), f"{os.environ['TF_VAR_name_prefix']}-vnet".lower())
overlaps = []
for item in existing:
    if (item["group"].lower(), item["name"].lower()) == target:
        continue
    if any(network.version == vnet.version and network.overlaps(vnet)
           for network in map(ip_network, item["prefixes"])):
        overlaps.append(f"{item['group']}/{item['name']}")
if overlaps:
    raise SystemExit("Foundation address space overlaps existing subscription virtual networks: " + ", ".join(overlaps))
print(f"No overlapping address space found across {len(existing)} visible subscription VNets other than the intended VNet.")
