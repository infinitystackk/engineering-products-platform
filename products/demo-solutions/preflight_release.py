"""Report local tool availability and explicitly identify unexecuted integration layers."""
import argparse
import json
from pathlib import Path
from shutil import which


def collect(kubeconfig):
    tools = {name: which(name) is not None for name in (
        "terraform", "helm", "kubectl", "kind", "docker", "podman", "argocd",
        "az", "promtool", "clamscan", "sigtool", "trivy", "openssl", "psql")}
    isolated_kubeconfig = bool(kubeconfig and kubeconfig.is_file())
    return {
        "mode": "local-prerequisites-only",
        "toolsAvailableOnPath": tools,
        "kubernetes": {"status": "not-executed", "explicitKubeconfigPresent": isolated_kubeconfig,
                       "required": ["read-only sandbox credentials", "verified cluster ownership", "isolated namespace"]},
        "azure": {"status": "not-executed",
                  "required": ["authorized sandbox subscription", "tagged disposable resource group", "dedicated backend"]},
        "hostedCI": {"status": "not-executed"},
        "cleanup": {"status": "not-applicable", "resourcesCreated": 0},
    }


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--kubeconfig", type=Path)
    args = parser.parse_args()
    print(json.dumps(collect(args.kubeconfig), sort_keys=True, indent=2))
