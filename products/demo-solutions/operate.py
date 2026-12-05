"""Operator workflows for v1.2 engineering packages. No cloud or cluster writes."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import random
import re
import shutil
import sqlite3
import stat
import subprocess
import sys
from datetime import datetime, timezone
from zipfile import BadZipFile, ZipFile

import check

ROOT = Path(__file__).resolve().parent
MAX = 8 * 1024 * 1024
IDENTIFIER = re.compile(r"[a-zA-Z0-9][a-zA-Z0-9._-]{0,127}")
SECRET_PATTERN = re.compile(
    rb"-----BEGIN [A-Z ]*PRIVATE KEY-----|AKIA[A-Z0-9]{16}|gh[pousr]_[A-Za-z0-9]{30,}|sk_live_[A-Za-z0-9]{12,}"
)


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read_json(path):
    require(path.stat().st_size <= MAX, "JSON input exceeds 8 MiB")
    return json.loads(path.read_text(encoding="utf-8"))


def digest(path):
    with path.open("rb") as stream:
        value = hashlib.sha256()
        for chunk in iter(lambda: stream.read(65536), b""):
            value.update(chunk)
    return value.hexdigest()


def run(argv, cwd=None, env=None, allowed=(0,)):
    require(isinstance(argv, list) and argv and all(isinstance(arg, str) for arg in argv),
            "Command must be an argument array")
    result = subprocess.run(argv, cwd=cwd, env=env, stdin=subprocess.DEVNULL, capture_output=True,
                            timeout=90, check=False)
    require(result.returncode in allowed, f"Tool failed with exit {result.returncode}: {Path(argv[0]).name}")
    require(len(result.stdout) <= MAX, "Tool output exceeds preview report limit")
    return result.stdout


def safe_name(value):
    require(isinstance(value, str) and IDENTIFIER.fullmatch(value), "Invalid resource identifier")
    return value


def stamp(value):
    parsed = datetime.fromisoformat(value.replace("Z", "+00:00"))
    require(parsed.tzinfo is not None, "Evidence timestamp requires an offset")
    return parsed


def fresh(value, now, max_age):
    return 0 <= (now - stamp(value)).total_seconds() <= max_age


def release(config):
    approval = config["approval"]
    artifact = Path(config["artifact"])
    cwd = Path(config.get("workspace", ".")).resolve(strict=True)
    require(artifact.resolve().is_relative_to(cwd), "Artifact must be in the reviewed workspace")
    # These are operator-provided CI argument arrays, never commands from an uploaded product.
    stages = ("build", "test", "scan", "smoke", "deploymentStatus")
    require(set(config["commands"]) == set(stages), "Five explicit stages are required")
    completed = []
    for stage in stages:
        output = run(config["commands"][stage], cwd)
        completed.append(stage)
        if stage == "build":
            verified = "sha256:" + digest(artifact)
            require(verified == approval["digest"] and approval["environment"] == config["environment"],
                    "Approval does not cover the built artifact and destination")
            require(bool(approval["reviewer"].strip()) and bool(config["publisher"].strip())
                    and approval["reviewer"].strip().casefold() != config["publisher"].strip().casefold()
                    and fresh(approval["approvedAt"], datetime.now(timezone.utc), 86400),
                    "Promotion requires a fresh independent approval")
        elif stage in {"scan", "smoke", "deploymentStatus"}:
            evidence = json.loads(output)
            require(evidence["digest"] == verified and evidence["passed"] is True,
                    f"{stage} evidence did not pass for the reviewed artifact")
    require("sha256:" + digest(artifact) == verified, "Artifact changed during verification")
    return {"stages": completed, "digest": verified, "environment": config["environment"],
            "decision": "eligible-for-reviewed-promotion", "onFailure": "hold; retain prior approved digest"}


def terraform(config):
    source = Path(config["directory"]).resolve(strict=True)
    artifact_dir = Path(config["reportDirectory"]).resolve()
    require(artifact_dir.is_dir() and not artifact_dir.is_relative_to(source)
            and not artifact_dir.stat().st_mode & 0o077,
            "Use an existing private report directory outside the Terraform root")
    plan = artifact_dir / "review.tfplan"
    require(not plan.exists(), "Refusing to overwrite a previous saved plan")
    env = {key: value for key, value in os.environ.items()
           if not key.startswith(("TF_CLI_ARGS", "TF_LOG")) and key not in {"TF_WORKSPACE", "TF_DATA_DIR"}}
    env["TF_IN_AUTOMATION"] = "1"
    env["TF_DATA_DIR"] = str(artifact_dir / "terraform-data")
    tool = config.get("terraform", "terraform")
    run([tool, "init", "-backend=false", "-input=false", "-lockfile=readonly"], source, env)
    run([tool, "validate", "-json"], source, env)
    var_files = []
    for value in config.get("varFiles", []):
        candidate = (source / value).resolve(strict=True)
        require(candidate.is_relative_to(source), "Variable file must be inside the reviewed root")
        var_files.append(f"-var-file={candidate}")
    run([tool, "plan", "-input=false", "-lock=false", f"-out={plan}", *var_files], source, env)
    document = json.loads(run([tool, "show", "-json", str(plan)], source, env))
    counts = Counter("replace" if {"delete", "create"} <= set(item["change"]["actions"])
                     else "+".join(item["change"]["actions"]) for item in document.get("resource_changes", []))
    findings = check.check_terraform(document)
    for action, limit in config.get("limits", {}).items():
        require(counts[action] <= check.integer(limit), "Configured action count exceeded")
    require(not findings, "; ".join(findings))
    fingerprint = digest(plan)
    cost = None
    if config.get("costEvidence"):
        estimate = read_json(Path(config["costEvidence"]))
        require(estimate["planSha256"] == fingerprint, "Cost estimate references a different plan")
        cost = {"monthlyMinorUnits": check.integer(estimate["monthlyMinorUnits"]),
                "currency": estimate["currency"]}
    return {"planSha256": fingerprint, "actions": dict(counts), "monthlyCost": cost,
            "decision": "review-required", "backend": "disabled"}


def argocd(config):
    application = safe_name(config["application"])
    server = safe_name(config["server"])
    tool = config.get("argocd", "argocd")
    status = json.loads(run([tool, "app", "get", application, "--server", server, "-o", "json"]))
    snapshot = status["status"]
    sync = snapshot["sync"]
    approved = config["expectedRevision"]
    findings = check.check_gitops({"status": snapshot, "expectedRevision": approved})
    operation = snapshot.get("operationState", {}).get("phase")
    resources = Counter(item.get("status", "Unknown") for item in snapshot.get("resources", []))
    conditions = sorted({item["type"] for item in snapshot.get("conditions", []) if IDENTIFIER.fullmatch(item["type"])})
    return {"passed": not findings, "findings": findings, "revision": sync["revision"],
            "sync": sync["status"], "health": snapshot["health"]["status"],
            "operation": operation, "resourceStatus": dict(resources), "conditionTypes": conditions,
            "recovery": "Review diff and previous Git revision; operator approves any sync or revert."}


def helm(config):
    chart = Path(config["chart"]).resolve(strict=True)
    namespace = safe_name(config["namespace"])
    name = safe_name(config["release"])
    tool = config.get("helm", "helm")
    require(config.get("values"), "At least one reviewed values file is required")
    overlays = []
    for filename in config["values"]:
        overlays.extend(["-f", str(Path(filename).resolve(strict=True))])
    run([tool, "lint", "--strict", str(chart), *overlays])
    # A single JSON workload is deliberately required, avoiding an unsafe YAML parser fallback.
    template = config.get("template", "templates/deployment.yaml")
    require(template == "templates/deployment.yaml", "Expected the reviewed Deployment template")
    output = run([tool, "template", name, str(chart), "--namespace", namespace,
                  "--show-only", template, *overlays]).decode()
    payload = "\n".join(line for line in output.splitlines() if not line.startswith(("#", "---")))
    deployment = json.loads(payload)
    findings = check.check_helm(deployment)
    for container in deployment["spec"]["template"]["spec"]["containers"]:
        security = container.get("securityContext", {})
        if (security.get("allowPrivilegeEscalation") is not False or security.get("runAsNonRoot") is not True
                or security.get("privileged", False) is not False
                or security.get("capabilities", {}).get("drop") != ["ALL"]
                or security.get("capabilities", {}).get("add")):
            findings.append("Require non-root, no escalation or privileged mode, and drop all capabilities")
    return {"passed": not findings, "findings": findings, "renderedSha256": hashlib.sha256(payload.encode()).hexdigest(),
            "namespace": namespace, "release": name}


def slo(config):
    findings = check.check_slo(config)
    target = config["target"]
    windows = {key: round(config[key]["errors"] / config[key]["requests"] / (1 - target), 6)
               for key in ("short", "long")}
    return {"passed": not findings, "findings": findings, "burnRates": windows,
            "severity": "page" if findings else "normal",
            "runbook": "Correlate rollout and error rate; preserve a previous approved release for rollback."}


def freshness(config):
    # SQLite opens the supplied database read-only. Parameters never become SQL identifiers.
    database = Path(config["database"]).resolve(strict=True)
    results = []
    with sqlite3.connect(database.as_uri() + "?mode=ro", uri=True) as connection:
        connection.execute("PRAGMA query_only=ON")
        for target in config["inventory"]:
            dataset, partition = target["dataset"], target["partition"]
            row = connection.execute(
                "SELECT completed_at, row_count FROM partitions WHERE dataset=? AND partition_id=?",
                (dataset, partition),
            ).fetchone()
            findings = ["Partition missing"] if row is None else check.check_freshness({
                "observedAt": config["observedAt"], "partitionAt": row[0], "rows": row[1],
                "maxMinutes": target["maxMinutes"], "minimumRows": target["minimumRows"],
            })
            results.append({"dataset": dataset, "partition": partition, "findings": findings})
    require(bool(results), "Dataset inventory is empty")
    return {"passed": not any(row["findings"] for row in results), "partitions": results}


def model(config):
    records = read_json(Path(config["predictions"]))
    require(isinstance(records, list) and 1 <= len(records) <= 10000, "Expected 1–10000 paired predictions")
    require(bool(config["dataset"]) and bool(config["baselineModel"]) and bool(config["candidateModel"]),
            "Dataset and both model versions are required")
    cohorts = defaultdict(list)
    for row in records:
        require(all(type(row[key]) is int and row[key] in (0, 1) for key in ("actual", "baseline", "candidate")),
                "Binary labels and predictions are required")
        cohort = safe_name(row["cohort"])
        require(cohort != "overall", "Cohort name overall is reserved")
        pair = (int(row["baseline"] == row["actual"]), int(row["candidate"] == row["actual"]))
        cohorts["overall"].append(pair)
        cohorts[cohort].append(pair)
    rng = random.Random(42)
    scores = {}
    for cohort, pairs in sorted(cohorts.items()):
        deltas = [candidate - baseline for baseline, candidate in pairs]
        samples = sorted(sum(rng.choices(deltas, k=len(deltas))) / len(deltas) for _ in range(100))
        scores[cohort] = {"n": len(pairs), "pairedAccuracyDelta": sum(deltas) / len(deltas),
                          "exploratoryBootstrap95": [samples[2], samples[97]]}
    tolerance = check.ratio(config["maxRegression"])
    minimum = check.integer(config.get("minimumCohortSize", 2), 1)
    failures = [name for name, data in scores.items()
                if data["n"] < minimum or data["pairedAccuracyDelta"] < -tolerance - 1e-12]
    return {"passed": not failures, "dataset": config["dataset"],
            "baselineModel": config["baselineModel"], "candidateModel": config["candidateModel"],
            "cohorts": scores, "failedCohorts": failures}


def kubernetes(config):
    tool = config.get("kubectl", "kubectl")
    base = [tool, "--context", safe_name(config["context"]), "--namespace",
            safe_name(config["namespace"]), "--request-timeout=10s"]
    pod = safe_name(config["pod"])
    pod_data = json.loads(run([*base, "get", "pod", pod, "-o", "json"]))
    events = json.loads(run([*base, "get", "events", "--field-selector",
                             f"involvedObject.kind=Pod,involvedObject.name={pod}", "-o", "json"]))
    findings = check.check_pod(pod_data | {"maxRestarts": config["maxRestarts"]})
    reasons = Counter({"unclassified": 0})
    for event in events.get("items", []):
        reason = event.get("reason", "")
        allowed = {"FailedScheduling", "Unhealthy", "Failed", "BackOff", "FailedMount", "Evicted", "OOMKilling", "FailedCreatePodSandBox"}
        reasons[reason if reason in allowed else "unclassified"] += 1
    services = None
    if "service" in config:
        raw = json.loads(run([*base, "get", "endpointslices", "-l",
                              f"kubernetes.io/service-name={safe_name(config['service'])}", "-o", "json"]))
        services = sum(1 for item in raw["items"] for endpoint in item["endpoints"]
                       if endpoint.get("conditions", {}).get("ready") is True)
        if not services:
            findings.append("Service has no ready endpoints")
    return {"passed": not findings, "findings": findings, "eventReasons": dict(reasons),
            "readyServiceEndpoints": services,
            "recovery": "Inspect restricted logs and node pressure with your on-call identity; approve manual recovery."}


def review(config):
    actual = digest(Path(config["artifact"]))
    created = datetime.now(timezone.utc)
    require(check.HEX.fullmatch(actual) and config["digest"] == actual, "Artifact digest changed")
    findings = check.check_review(config)
    require(not findings, "; ".join(findings))
    require(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", config["version"]), "Use a three-part release version")
    for key in ("scannedAt", "approvedAt"):
        require(fresh(config[key], created, 86400), "Scan or approval evidence expired")
    require(config["scanPassed"] is True and config["testsPassed"] is True,
            "Real scan and test evidence are required")
    return {"releaseVersion": config["version"], "sha256": actual, "reviewer": config["reviewer"],
            "publisher": config["publisher"], "approvedAt": config["approvedAt"],
            "scannedAt": config["scannedAt"], "decision": "gates-passed; publication separate"}


def seller(config):
    artifact = Path(config["archive"])
    require(artifact.is_file() and not artifact.is_symlink() and artifact.stat().st_size <= MAX,
            "Expected an ordinary ZIP of at most 8 MiB")
    actual = digest(artifact)
    require(actual == config["sha256"], "Package digest mismatch")
    require(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", config["version"]), "Use a three-part release version")
    filenames = set()
    with ZipFile(artifact) as archive:
        entries = archive.infolist()
        require(0 < len(entries) <= 100 and sum(item.file_size for item in entries) <= MAX,
                "Archive exceeds entry or expanded-byte limit")
        for item in entries:
            path = PurePosixPath(item.filename)
            normalized = path.as_posix().casefold()
            require(not path.is_absolute() and all(part not in {".", ".."} for part in path.parts)
                    and not any(char in item.filename for char in ("\\", ":"))
                    and normalized not in filenames and not item.is_dir() and not item.flag_bits & 1
                    and stat.S_IFMT(item.external_attr >> 16) in (stat.S_IFREG, 0)
                    and path.suffix.casefold() in {".md", ".txt", ".json", ".yaml", ".yml", ".py", ".tf", ".sql"}
                    and item.file_size <= 1024 * 1024 and item.file_size <= 200 * max(item.compress_size, 1),
                    "Archive contains an unsafe or unsupported entry")
            filenames.add(normalized)
            data = archive.read(item)
            require(not SECRET_PATTERN.search(data), "Credential-like material found in archive")
            data.decode("utf-8")
    scanner = shutil.which("clamscan")
    result = "scanner-unavailable"
    if scanner:
        version = run([scanner, "--version"]).decode(errors="replace").strip().split("/")
        signature = None
        if len(version) >= 3:
            try:
                signature = datetime.strptime(version[-1].strip(), "%a %b %d %H:%M:%S %Y").astimezone(timezone.utc)
            except ValueError:
                pass
        now = datetime.now(timezone.utc)
        if signature and 0 <= (now - signature).total_seconds() <= 7 * 86400:
            check_result = subprocess.run(
                [scanner, "--no-summary", "--max-filesize=8M", "--max-scansize=16M", "--", str(artifact.resolve())],
                stdin=subprocess.DEVNULL, capture_output=True, timeout=90, check=False)
            result = {0: "clean", 1: "detected"}.get(check_result.returncode, "scanner-error")
        else:
            result = "signatures-unverified"
    require(digest(artifact) == actual, "Artifact changed during validation")
    return {"passed": result == "clean", "structurePassed": True, "version": config["version"],
            "sha256": actual, "files": sorted(filenames), "malware": result}


OPERATIONS = dict(zip(check.CHECKS, (
    release, terraform, argocd, helm, slo, freshness, model, kubernetes, review, seller
), strict=True))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("config", type=Path)
    args = parser.parse_args()
    os.umask(0o077)
    try:
        slug = read_json(ROOT / "package.json")["slug"]
        report = OPERATIONS[slug](read_json(args.config))
        print(json.dumps(report, sort_keys=True))
        return 0 if report.get("passed", True) else 1
    except (ValueError, TypeError, KeyError, AttributeError, OSError, subprocess.SubprocessError,
            BadZipFile, sqlite3.DatabaseError) as error:
        print(json.dumps({"passed": False, "failure": str(error) if type(error) is ValueError else "Invalid input or unavailable integration"}))
        return 1


if __name__ == "__main__":
    sys.exit(main())
