"""Review and apply a saved Azure Terraform plan on an authorized executor."""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile


STACKS = ("foundation", "application-platform", "container-platform", "data-platform", "integration-platform")
ENVIRONMENTS = ("dev", "test", "staging", "prod")
HASH = re.compile(r"[0-9a-f]{64}")
ROOT = Path(__file__).resolve().parents[1]


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sha(path):
    digest = hashlib.sha256()
    with Path(path).open("rb") as file:
        for chunk in iter(lambda: file.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def run(argv, cwd=None, environment=None, statuses=(0,)):
    result = subprocess.run(argv, cwd=cwd, env=environment, capture_output=True,
                            timeout=1800, check=False)
    require(result.returncode in statuses, f"{argv[0]} {argv[1]} failed with exit {result.returncode}")
    return result


def check_backend(path, stack, target):
    field_pattern = re.compile(r'^([a-z_]+)\s*=\s*"([a-zA-Z0-9_.-]+)"$')
    fields = {}
    for line in path.read_text().splitlines():
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        match = field_pattern.fullmatch(line.strip())
        require(match and match[1] not in fields, "Invalid or duplicate backend field")
        fields[match[1]] = match[2]
    require(set(fields) == {"resource_group_name", "storage_account_name", "container_name", "key"},
            "Backend config must contain only resource group, storage account, container, and state key")
    require(re.fullmatch(r"[a-z0-9]{3,24}", fields["storage_account_name"]), "Invalid state storage account")
    require(fields["container_name"] == f"terraform-{target}" and fields["key"] == f"{stack}.tfstate",
            "Backend must use the selected environment's dedicated container and stack key")


def review(document):
    require(document.get("complete") is True and not document.get("errored")
            and not document.get("deferred_changes"), "Incomplete or errored Terraform plan")
    require(not document.get("resource_drift"), "Drift detected; reconcile independently before deployment")
    counts = Counter()
    for entry in document.get("resource_changes", []):
        change = entry["change"]
        require(not change.get("importing") and not entry.get("previous_address") and not entry.get("deposed"),
                "Imports, moves and deposed instances need separate review")
        actions = change["actions"]
        require(actions in (["create"], ["update"], ["read"], ["no-op"]),
                "Delete, replace or unknown Terraform action prohibited")
        counts[actions[0]] += 1
    return dict(sorted(counts.items()))


def verify_convergence(terraform, variables):
    # A normal plan refreshes Azure and compares the result with the desired configuration.
    # Refresh-only cannot detect unapplied configuration changes.
    result = terraform("plan", "-input=false", "-lock-timeout=60s", "-detailed-exitcode",
                       f"-var-file={variables}", statuses=(0, 2))
    require(result.returncode == 0, "Apply completed but the post-apply plan still proposes changes")


def receipt_data(commit, target, stack, backend, variables, plan):
    return {"format": 1, "commit": commit, "environment": target, "stack": stack,
            "backendSha256": sha(backend), "variablesSha256": sha(variables), "savedPlanSha256": sha(plan)}


def verify_receipt(receipt, expected_sha, actual):
    require(HASH.fullmatch(expected_sha) and sha(receipt) == expected_sha,
            "Receipt does not match independently approved SHA-256")
    require(json.loads(receipt.read_bytes()) == actual, "Plan, commit, backend or environment mismatch")


def configuration(stack, target):
    path = ROOT / "environments" / target
    variables = path / f"{stack}.tfvars.json"
    backend = path / f"{stack}.backend.hcl"
    check_backend(backend, stack, target)
    settings = json.loads(variables.read_bytes())
    require(settings.get("environment") == target, "Variables do not match selected environment")
    require(os.getenv("ARM_USE_OIDC") == "true" and os.getenv("ARM_USE_AZUREAD") == "true",
            "Deployment requires OIDC and Azure AD backend authentication")
    for field in ("CLIENT_ID", "TENANT_ID", "SUBSCRIPTION_ID"):
        require(os.getenv(f"ARM_{field}"), "ARM pipeline identity configuration is incomplete")
    for field in ("tenant_id", "subscription_id"):
        require(settings[field] == os.environ[f"ARM_{field.upper()}"], "Identity and stack target do not match")
    require(not any(os.getenv(key) for key in ("ARM_ACCESS_KEY", "ARM_SAS_TOKEN", "ARM_CLIENT_SECRET",
                                               "ARM_CLIENT_CERTIFICATE_PATH")),
            "Long-lived Azure credentials are prohibited")
    return backend, variables


def deploy(args):
    cwd = ROOT / "stacks" / args.stack
    target = args.environment
    require(cwd.is_dir(), "Unknown or unavailable stack")
    commit = run(["git", "rev-parse", "HEAD"], ROOT).stdout.decode().strip()
    require(re.fullmatch(r"[0-9a-f]{40}", commit) and commit == args.commit, "Checkout differs from approved SHA")
    require(not run(["git", "status", "--porcelain", "--untracked-files=all"], ROOT).stdout.strip(),
            "Use an unmodified reviewed checkout")
    backend, variables = configuration(args.stack, target)
    output = args.evidence.resolve()
    require(not output.is_relative_to(ROOT), "Evidence directory must be outside the Azure product")
    environment = {k: v for k, v in os.environ.items()
                   if not k.startswith(("TF_CLI_ARGS", "TF_VAR_", "TF_LOG"))
                   and k not in {"TF_WORKSPACE", "TF_DATA_DIR", "TF_CLI_CONFIG_FILE", "TF_REATTACH_PROVIDERS"}}
    environment["TF_IN_AUTOMATION"] = "1"
    with tempfile.TemporaryDirectory(prefix="epp-azure-") as temporary:
        work = Path(temporary)
        environment["TF_DATA_DIR"] = str(work / "data")
        plan = work / "approved.tfplan"
        receipt = work / "receipt.json"
        if args.operation == "apply":
            for source, target_path in ((output / "approved.tfplan", plan), (output / "receipt.json", receipt)):
                require(source.is_file() and not source.is_symlink(), "Missing reviewed deployment evidence")
                shutil.copyfile(source, target_path)
            verify_receipt(receipt, args.approved_sha256,
                           receipt_data(commit, target, args.stack, backend, variables, plan))
        else:
            require(not output.exists(), "Refusing to overwrite an evidence directory")

        def terraform(*argv, statuses=(0,)):
            return run(["terraform", *argv], cwd, environment, statuses)

        terraform("init", "-input=false", "-lockfile=readonly", f"-backend-config={backend}")
        terraform("validate", "-no-color")
        if args.operation in ("plan", "drift"):
            terraform("plan", "-input=false", "-lock-timeout=60s", "-detailed-exitcode",
                      *(["-refresh-only"] if args.operation == "drift" else []),
                      f"-var-file={variables}", f"-out={plan}", statuses=(0, 2))
        document = json.loads(terraform("show", "-json", str(plan)).stdout)
        counts = review(document)
        if args.operation == "drift":
            require(not any(action in counts for action in ("create", "update")), "Drift detected")
            print("No drift detected")
            return
        if args.operation == "apply":
            terraform("apply", "-input=false", "-lock-timeout=60s", str(plan))
            print(json.dumps({"operation": "reviewed-apply", "planActions": counts}, sort_keys=True), flush=True)
            # A failure here is a verification failure after mutation, never a reason to retry the apply blindly.
            verify_convergence(terraform, variables)
            print("Post-apply Azure refresh and configuration convergence check passed")
            return
        receipt.write_text(json.dumps(receipt_data(commit, target, args.stack, backend, variables, plan),
                                      sort_keys=True) + "\n")
        output.mkdir(mode=0o700)
        shutil.copyfile(plan, output / plan.name)
        shutil.copyfile(receipt, output / receipt.name)
        print(json.dumps({"receiptSha256": sha(receipt), "actions": counts}, sort_keys=True))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("plan", "apply", "drift"))
    parser.add_argument("stack", choices=STACKS)
    parser.add_argument("environment", choices=ENVIRONMENTS)
    parser.add_argument("--commit", required=True)
    parser.add_argument("--evidence", type=Path, required=True)
    parser.add_argument("--approved-sha256", default="")
    os.umask(0o077)
    try:
        args = parser.parse_args()
        require(args.operation == "apply" or not args.approved_sha256, "Approval is only accepted for apply")
        deploy(args)
    except (ValueError, OSError, KeyError, TypeError, subprocess.TimeoutExpired) as error:
        # Raw provider errors, argument strings and Terraform JSON may contain secrets.
        print(f"Deployment denied: {error}" if type(error) is ValueError else "Deployment denied: invalid input or unavailable tool", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
