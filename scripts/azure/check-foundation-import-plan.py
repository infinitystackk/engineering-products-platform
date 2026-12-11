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
    rejected_outputs = 0
    accepted_drift = []
    accepted_outputs = []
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
    for resource in plan.get("resource_drift", []):
        entry = refresh_diagnostic(resource)
        if entry["classification"] != "empty_collection_normalization":
            rejected.append(entry)
        else:
            accepted_drift.append(entry)

    for name, output in sorted(plan.get("output_changes", {}).items()):
        if output.get("actions") == ["no-op"]:
            continue
        permitted_database_fqdn = (
            name == "database_fqdn" and output.get("actions") == ["create"]
            and output.get("before") is None and output.get("after") is not None
            and output.get("after_unknown") is not True
        )
        entry = {
            "output": "database_fqdn" if permitted_database_fqdn else "<unreviewed>",
            "actions": output.get("actions", []),
            "before_set": output.get("before") is not None,
            "after_set": output.get("after") is not None,
            "after_unknown": output.get("after_unknown") is True,
        }
        if not permitted_database_fqdn:
            rejected_outputs += 1
        else:
            accepted_outputs.append(entry)
    incomplete = bool(plan.get("errored") or plan.get("deferred_changes"))
    if rejected or seen != expected or rejected_outputs or incomplete:
        for entry in rejected:
            print(json.dumps(entry))
        if seen != expected:
            print(json.dumps({
                "missing_imports": sorted(expected.keys() - seen.keys()),
                "unexpected_imports": sorted(seen.keys() - expected.keys()),
                "mismatched_imports": sorted(
                    address for address in seen.keys() & expected.keys()
                    if seen[address] != expected[address]
                ),
            }))
        if rejected_outputs:
            print(f"Unreviewed output changes: {rejected_outputs}")
        if incomplete:
            print("Terraform reported errors or deferred changes.")
        raise ValueError("Plan differs from the eleven exact imports or includes other actions")
    for entry in accepted_drift + accepted_outputs:
        print(json.dumps(entry))
    for address in expected:
        print(f"Verified import: {address}")


def equivalent_empty_collections(before, after):
    """Only collapse null/empty collections; preserve every populated value."""
    if type(before) is type(after):
        if isinstance(before, dict):
            return before.keys() == after.keys() and all(
                equivalent_empty_collections(before[key], after[key]) for key in before
            )
        if isinstance(before, list):
            return len(before) == len(after) and all(
                equivalent_empty_collections(left, right) for left, right in zip(before, after)
            )
        return before == after
    return ((before is None and after in ([], {}))
            or (after is None and before in ([], {})))


def refresh_diagnostic(resource):
    entry = diagnostic(resource, "refresh_drift")
    change = resource["change"]
    before = change.get("before")
    after = change.get("after")
    comparable = (change["actions"] == ["update"] and isinstance(before, dict)
                  and isinstance(after, dict) and not change.get("after_unknown"))
    entry["classification"] = (
        "empty_collection_normalization"
        if comparable and equivalent_empty_collections(before, after)
        else "requires_review"
    )
    if (resource["address"] == "azurerm_virtual_network.marketplace" and comparable
            and "subnet" in entry["changed_attributes"]
            and isinstance(before.get("subnet"), list)
            and isinstance(after.get("subnet"), list)):
        entry["subnet_count_before"] = len(before["subnet"])
        entry["subnet_count_after"] = len(after["subnet"])
    return entry


def review_refresh(plan):
    """Report state drift without exposing before/after values or permitting mutations."""
    if plan.get("errored") or plan.get("deferred_changes") or plan.get("complete") is not True:
        raise ValueError("Terraform did not produce a complete refresh-only plan")
    for resource in plan.get("resource_changes", []):
        change = resource["change"]
        if (change.get("importing") is not None or resource.get("previous_address")
                or resource.get("deposed") or (change["actions"] != ["no-op"]
                and not (change["actions"] == ["read"] and resource["mode"] == "data"))):
            raise ValueError("Refresh review contains an unexpected planned resource action")
    drift = plan.get("resource_drift", [])
    for resource in drift:
        print(json.dumps(refresh_diagnostic(resource)))
    changed_outputs = 0
    for name, change in sorted(plan.get("output_changes", {}).items()):
        if change.get("actions") == ["no-op"]:
            continue
        changed_outputs += 1
        print(json.dumps({
            "output": name if re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", name) else "<unrecognized>",
            "actions": change["actions"],
            "before_set": change.get("before") is not None,
            "after_set": change.get("after") is not None,
            "after_unknown": change.get("after_unknown") is True,
        }))
    print(f"Refresh review only: {len(drift)} resource drift entries; "
          f"{changed_outputs} output changes. State was not written.")


def verify_state(state, expected):
    if state["lineage"] != "823bcc64-360c-83fd-a5ed-08788892e450" or state["serial"] <= 4:
        raise ValueError("Post-import state has unexpected lineage or serial")
    found = {}
    for resource in state["resources"]:
        if resource["mode"] != "managed":
            continue
        base = ".".join(filter(None, (resource.get("module"), resource["type"], resource["name"])))
        for instance in resource["instances"]:
            address = base
            if "index_key" in instance:
                address += "[" + json.dumps(instance["index_key"]) + "]"
            if address in expected and not instance.get("deposed"):
                found[address] = instance["attributes"]["id"].casefold()
    if found != expected:
        raise ValueError("Post-import state does not contain every mapped ID")


if __name__ == "__main__":
    try:
        if sys.argv[1] == "verify-state":
            verify_state(json.loads(Path(sys.argv[2]).read_text()), mappings(Path(sys.argv[3]), sys.argv[4]))
        elif sys.argv[1] == "review-refresh":
            review_refresh(json.loads(Path(sys.argv[2]).read_text()))
        else:
            check(json.loads(Path(sys.argv[1]).read_text()), mappings(Path(sys.argv[2]), sys.argv[3]))
    except ValueError as error:
        print(str(error) if type(error) is ValueError else "Invalid plan JSON")
        sys.exit(1)
