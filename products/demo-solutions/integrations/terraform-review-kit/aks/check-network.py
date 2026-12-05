"""Check IPv4 AKS profile and optionally compare the connected network inventory."""
import argparse
from ipaddress import IPv4Network
from itertools import combinations
import json
from pathlib import Path
import sys


def validate(profile, connected):
    vnet, nodes, pods, services = (IPv4Network(profile[key]) for key in
                                    ("vnet_cidr", "node_cidr", "pod_cidr", "service_cidr"))
    if not nodes.subnet_of(vnet) or nodes == vnet:
        raise ValueError("The node range must be a proper subnet of the VNet.")
    if any(a.overlaps(b) for a, b in combinations([vnet, pods, services], 2)):
        raise ValueError("VNet, pod and service ranges overlap.")
    if services.num_addresses < 16 or pods.prefixlen > 23:
        raise ValueError("Service or pod range is too small.")
    if any(IPv4Network(cidr).overlaps(network) for cidr in connected for network in (vnet, pods, services)):
        raise ValueError("An AKS range overlaps the connected-network inventory.")
    for cidr in profile.get("api_authorized_cidrs", []):
        if IPv4Network(cidr).prefixlen == 0:
            raise ValueError("Unrestricted API CIDR.")
    return {"passed": True, "connectedRangesChecked": len(connected)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("profile", type=Path)
    parser.add_argument("--connected", type=Path, help="JSON list of existing connected IPv4 CIDRs")
    args = parser.parse_args()
    try:
        print(json.dumps(validate(json.loads(args.profile.read_text()),
                                  json.loads(args.connected.read_text()) if args.connected else [])))
        return 0
    except (KeyError, ValueError, OSError, TypeError) as error:
        print(json.dumps({"passed": False, "reason": str(error)}))
        return 1


if __name__ == "__main__":
    sys.exit(main())
