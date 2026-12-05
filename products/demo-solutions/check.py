"""Read-only engineering checks over local, approved input snapshots."""
import argparse
from datetime import datetime
import hashlib
import json
import math
from pathlib import Path, PurePosixPath
import re
import stat
import sys
from zipfile import BadZipFile, ZipFile

DIGEST = re.compile(r"sha256:[a-f0-9]{64}")
HEX = re.compile(r"[a-f0-9]{64}")
MAX_INPUT = 2 * 1024 * 1024


def integer(value, minimum=0):
    if type(value) is not int or value < minimum:
        raise ValueError("Invalid integer")
    return value


def ratio(value, *, positive=False):
    if type(value) not in (int, float) or not math.isfinite(value) or not 0 <= value <= 1 or (positive and value == 0):
        raise ValueError("Invalid ratio")
    return value


def check_pipeline(data):
    candidate = data["candidateDigest"]
    return [] if (DIGEST.fullmatch(candidate) and candidate == data["testedDigest"]
                  and data["scanPassed"] is True and data["smokePassed"] is True) else ["Promotion evidence failed"]


def check_terraform(data):
    errors = []
    if data.get("complete") is not True or data.get("errored") or data.get("resource_drift") or data.get("deferred_changes"):
        errors.append("Incomplete, failed or drifted plan")
    for resource in data["resource_changes"]:
        actions = resource["change"]["actions"]
        if actions not in (["no-op"], ["create"], ["update"], ["read"]) or resource.get("deposed"):
            errors.append("Unsupported, destructive or deposed resource action")
    return errors


def check_gitops(data):
    sync = data["status"]["sync"]
    return [] if (re.fullmatch(r"[a-f0-9]{40}|[a-f0-9]{64}", data["expectedRevision"])
                  and data["expectedRevision"] == sync["revision"] and sync["status"] == "Synced"
                  and data["status"]["health"]["status"] == "Healthy") else ["Reviewed revision is not synced and healthy"]


def check_helm(data):
    if data["kind"] != "Deployment":
        return ["Expected a Deployment"]
    containers = data["spec"]["template"]["spec"]["containers"]
    if not containers:
        return ["Deployment contains no containers"]
    for container in containers:
        if not re.search(r"@sha256:[a-f0-9]{64}$", container["image"]):
            return ["Container image requires an immutable digest"]
        if not all(container.get(probe) for probe in ("readinessProbe", "livenessProbe")):
            return ["Container probes are missing"]
        resources = container["resources"]
        if not all(resources.get(bound, {}).get(key) for bound in ("requests", "limits") for key in ("cpu", "memory")):
            return ["CPU or memory budget is missing"]
    return []


def check_slo(data):
    target = ratio(data["target"], positive=True)
    threshold = data["burnThreshold"]
    if target == 1 or type(threshold) not in (int, float) or not math.isfinite(threshold) or threshold <= 0:
        raise ValueError("Invalid target or burn threshold")
    def burn(window):
        requests = integer(window["requests"], 1)
        errors = integer(window["errors"])
        if errors > requests:
            raise ValueError("Errors exceed requests")
        return errors / requests / (1 - target)
    rates = [burn(data[window]) for window in ("short", "long")]
    return ["Error budget burn threshold exceeded in both windows"] if min(rates) >= threshold else []


def check_freshness(data):
    observed, partition = (datetime.fromisoformat(data[key].replace("Z", "+00:00"))
                           for key in ("observedAt", "partitionAt"))
    if observed.tzinfo is None or partition.tzinfo is None:
        raise ValueError("Timestamps must include an offset")
    age = (observed - partition).total_seconds() / 60
    errors = ["Partition is stale or future-dated"] if not 0 <= age <= integer(data["maxMinutes"], 1) else []
    if integer(data["rows"]) < integer(data["minimumRows"], 1):
        errors.append("Partition is incomplete")
    return errors


def check_model(data):
    baseline, candidate = data["baseline"], data["candidate"]
    if not data["dataset"] or data["dataset"] != data["candidateDataset"] or set(baseline) != set(candidate) or "overall" not in baseline:
        return ["Dataset or evaluation slices differ"]
    tolerance = ratio(data["tolerance"])
    return ["Metric regression exceeds tolerance"] if any(
        ratio(baseline[key]) - ratio(candidate[key]) > tolerance + 1e-12 for key in baseline) else []


def check_pod(data):
    statuses = data["status"]["containerStatuses"]
    if data["status"]["phase"] != "Running" or not statuses:
        return ["Pod is not running with known container status"]
    errors = []
    for container in statuses:
        if container["ready"] is not True or integer(container["restartCount"]) > integer(data["maxRestarts"]):
            reason = container.get("state", {}).get("waiting", {}).get("reason")
            errors.append(reason if reason in {"CrashLoopBackOff", "ImagePullBackOff", "ErrImagePull"} else "Container not ready or restart budget exceeded")
    return errors


def check_review(data):
    digest = data["digest"]
    identities = [data[key] for key in ("seller", "reviewer", "publisher")]
    return [] if (HEX.fullmatch(digest) and digest == data["scannedDigest"] == data["approvedDigest"]
                  and all(isinstance(identity, str) and identity.strip() for identity in identities)
                  and len({identity.strip().casefold() for identity in identities}) == 3) else ["Digest mismatch or reviewer independence failed"]


def check_zip(data):
    path = Path(data["archive"])
    if path.is_absolute() or not path.resolve().is_relative_to(Path.cwd()) or not path.is_file() or path.stat().st_size > MAX_INPUT:
        return ["Expected a bounded ZIP under the working directory"]
    if not HEX.fullmatch(data["sha256"]) or hashlib.sha256(path.read_bytes()).hexdigest() != data["sha256"]:
        return ["Package digest mismatch"]
    with ZipFile(path) as archive:
        entries = archive.infolist()
        if not entries or len(entries) > 25 or sum(item.file_size for item in entries) > MAX_INPUT:
            return ["ZIP exceeds demo limits"]
        seen = set()
        for item in entries:
            name = PurePosixPath(item.filename)
            key = item.filename.casefold()
            if (name.is_absolute() or ".." in name.parts or "\\" in item.filename or ":" in item.filename
                    or key in seen or item.flag_bits & 1 or item.is_dir()
                    or stat.S_IFMT(item.external_attr >> 16) not in (0, stat.S_IFREG)
                    or name.suffix.casefold() not in {".md", ".txt"}):
                return ["Unsupported archive entry"]
            seen.add(key)
            archive.read(item).decode("utf-8")
    return []


CHECKS = {
    "pipeline-release-checklist": check_pipeline, "terraform-review-kit": check_terraform,
    "argocd-sync-runbook": check_gitops, "helm-values-workbook": check_helm, "slo-alert-playbook": check_slo,
    "data-freshness-workbook": check_freshness, "model-evaluation-scorecard": check_model,
    "kubernetes-incident-notes": check_pod, "published-demo-0ce6b205": check_review,
    "seller-local-f542e0d57b": check_zip,
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path)
    args = parser.parse_args()
    try:
        spec = json.loads(Path(__file__).with_name("package.json").read_text())
        if args.input.stat().st_size > MAX_INPUT:
            raise ValueError("Input too large")
        errors = CHECKS[spec["slug"]](json.loads(args.input.read_text(encoding="utf-8")))
    except (OSError, ValueError, TypeError, KeyError, AttributeError, RuntimeError, BadZipFile):
        errors = ["Invalid, unreadable or unsupported input"]
    print(json.dumps({"passed": not errors, "findings": errors}))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
