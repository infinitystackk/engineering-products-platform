"""Report changing Terraform JSON schema paths without printing plan values."""
import json
from pathlib import Path
import sys


SCHEMA_KEYS = set("""
applyable checks complete configuration errored format_version output_changes
planned_values prior_state proposed_unknown relevant_attributes resource_changes
resource_drift terraform_version variables root_module child_modules resources
outputs address name type mode index provider_name values sensitive_values
schema_version change actions before after after_unknown before_sensitive
after_sensitive action_reason importing replace_paths expressions references
constant_value provider_config module_calls variables resolved depends_on
""".split())
MISSING = object()


def canonical(value):
    return json.dumps(value, sort_keys=True)


def compare(left, right, path="plan"):
    if isinstance(left, dict) and isinstance(right, dict):
        differences = set()
        for key in left.keys() | right.keys():
            label = key if key in SCHEMA_KEYS else "<redacted-key>"
            differences.update(compare(left.get(key, MISSING), right.get(key, MISSING), f"{path}.{label}"))
        return differences
    if isinstance(left, list) and isinstance(right, list):
        if canonical(left) == canonical(right):
            return set()
        if sorted(map(canonical, left)) == sorted(map(canonical, right)):
            return {f"{path} (array ordering differs)"}
        if len(left) == len(right):
            return set().union(*(compare(a, b, f"{path}[]") for a, b in zip(left, right)))
    if type(left) is type(right) and left == right:
        return set()
    return {path}


if __name__ == "__main__":
    plans = [json.loads(Path(path).read_text()) for path in sys.argv[1:]]
    for plan in plans:
        plan.pop("timestamp", None)
    differences = sorted(compare(*plans))
    if differences:
        print("Diagnostic plans differed at these schema paths. Values were withheld:")
        for field in differences[:80]:
            print(f"- {field}")
        if len(differences) > 80:
            print(f"- {len(differences) - 80} more schema paths withheld.")
    else:
        print("Both plans matched apart from the excluded top-level timestamp.")
