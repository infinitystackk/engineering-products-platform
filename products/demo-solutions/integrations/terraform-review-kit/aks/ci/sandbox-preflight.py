"""Read-only safety preflight for an explicitly identified, tagged Azure sandbox."""
import argparse
import json
import re
import subprocess
import sys

UUID = re.compile(r"[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}", re.I)


def azure(*args):
    result = subprocess.run(["az", *args, "--only-show-errors", "-o", "json"],
                            capture_output=True, timeout=20, check=False)
    if result.returncode:
        raise ValueError("Azure CLI authentication or resource read failed")
    return json.loads(result.stdout)


def inspect(subscription, group, run_id):
    if not UUID.fullmatch(subscription) or not re.fullmatch(r"[a-f0-9]{12}", run_id) or group != f"epp-sandbox-{run_id}":
        raise ValueError("Exact subscription UUID and disposable resource group convention required")
    account = azure("account", "show", "--subscription", subscription)
    if account.get("id", "").lower() != subscription.lower() or account.get("state") != "Enabled":
        raise ValueError("Requested sandbox subscription is unavailable")
    metadata = azure("group", "show", "--subscription", subscription, "--name", group)
    tags = metadata.get("tags") or {}
    if tags.get("epp-disposable") != "true" or tags.get("epp-run") != run_id:
        raise ValueError("Resource group lacks exact disposable ownership tags")
    inventory = azure("resource", "list", "--subscription", subscription, "--resource-group", group)
    return {"passed": True, "operation": "read-only-sandbox-inventory", "runId": run_id,
            "resourceTypes": sorted(item["type"] for item in inventory), "resourceCount": len(inventory)}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--subscription", required=True)
    parser.add_argument("--group", required=True)
    parser.add_argument("--run-id", required=True)
    args = parser.parse_args()
    try:
        print(json.dumps(inspect(args.subscription, args.group, args.run_id)))
    except (ValueError, KeyError, OSError, subprocess.SubprocessError) as error:
        print(json.dumps({"passed": False, "reason": str(error) if type(error) is ValueError else "Invalid ARM response"}))
        sys.exit(1)
