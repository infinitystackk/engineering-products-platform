"""Reject any change other than the eleven reviewed foundation imports."""
import json
import re
from pathlib import Path
import sys


def mappings(path, scope):
    matches = re.findall(
        r'^import \{\n  to = (.+)\n  id = "\$\{local\.recovery_resource_group_id\}(/providers/[^"]+)"\n\}',
        path.read_text(), re.MULTILINE,
    )
    result = {address: (scope + suffix).casefold() for address, suffix in matches}
    if len(matches) != 11 or len(result) != 11:
        raise ValueError("Expected eleven unique reviewed import mappings")
    return result


def diagnostic(resource, source):
    change = resource["change"]
    before = change.get("before") or {}
    after = change.get("after") or {}
    attributes = sorted(
        key for key in before.keys() | after.keys()
        if re.fullmatch(r"[a-z][a-z0-9_]*", key) and before.get(key) != after.get(key)
    )
    return {
        "address": resource["address"],
        "source": source,
        "actions": change["actions"],
        "importing": change.get("importing") is not None,
        "changed_attributes": attributes,
    }


def check(plan, expected):
    seen = {}
    rejected = []
    for resource in plan["resource_changes"]:
        address = resource["address"]
        change = resource["change"]
        importing = change.get("importing")
        actions = change["actions"]
        invalid = (resource.get("previous_address") or resource.get("deposed")
                or actions not in (["no-op"], ["read"])
                or actions == ["read"] and resource["mode"] != "data")
        if importing is not None:
            if address in seen or actions != ["no-op"] or resource["mode"] != "managed":
                invalid = True
            seen[address] = importing.get("id", "").casefold()
        if invalid:
            rejected.append(diagnostic(resource, "proposed_change"))
    if plan.get("errored") or plan.get("deferred_changes"):
        raise ValueError("Terraform did not produce a complete import plan")
    for resource in plan.get("resource_drift", []):
        rejected.append(diagnostic(resource, "refresh_drift"))
    if rejected or seen != expected:
        for entry in rejected:
            print(json.dumps(entry))
        raise ValueError("Plan differs from the eleven exact imports or includes other actions")
    for address in expected:
        print(f"Verified import: {address}")


if __name__ == "__main__":
    try:
        check(json.loads(Path(sys.argv[1]).read_text()), mappings(Path(sys.argv[2]), sys.argv[3]))
    except ValueError as error:
        print(str(error) if type(error) is ValueError else "Invalid plan JSON")
        sys.exit(1)
