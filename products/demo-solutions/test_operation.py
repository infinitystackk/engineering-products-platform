"""Exercise the operation from an extracted ZIP using isolated fixtures."""
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parent
SLUG = json.loads((ROOT / "package.json").read_text())["slug"]
OPERATIONS = {}


def operation(slug):
    def register(test):
        OPERATIONS[slug] = test
        return test
    return register


def write(path, value):
    path.write_text(json.dumps(value))
    return str(path)


def exercise(root, config, expected=0):
    path = write(root / "operation.json", config)
    result = subprocess.run([sys.executable, str(ROOT / "operate.py"), path],
                            cwd=ROOT, text=True, capture_output=True, timeout=150)
    report = json.loads(result.stdout)
    assert result.returncode == expected, report
    return report


def cli(root, responses):
    path = root / "fixture-cli"
    path.write_text("#!/usr/bin/env python3\nimport json, sys\n"
                    f"responses = {responses!r}\n"
                    "print(json.dumps(responses[tuple(sys.argv[1:])]))\n")
    path.chmod(0o700)
    return str(path)


def now():
    return datetime.now(timezone.utc).isoformat()


@operation("pipeline-release-checklist")
def release(root):
    artifact = root / "artifact.txt"
    checksum = "sha256:" + hashlib.sha256(b"candidate").hexdigest()
    evidence = json.dumps({"digest": checksum, "passed": True})
    commands = {key: [sys.executable, "-c", f"print({evidence!r})"]
                for key in ("scan", "smoke", "deploymentStatus")}
    commands["build"] = [sys.executable, "-c",
                         "from pathlib import Path; Path('artifact.txt').write_bytes(b'candidate')"]
    commands["test"] = [sys.executable, "-c",
                        "from pathlib import Path; assert Path('artifact.txt').read_bytes() == b'candidate'"]
    approval = {"digest": checksum, "environment": "sandbox", "reviewer": "reviewer", "approvedAt": now()}
    config = {"workspace": str(root), "artifact": str(artifact), "commands": commands,
              "environment": "sandbox", "publisher": "operator", "approval": approval}
    assert len(exercise(root, config)["stages"]) == 5
    exercise(root, config | {"approval": approval | {"reviewer": " OPERATOR "}}, 1)
    commands["scan"] = [sys.executable, "-c", "print('{}')"]
    exercise(root, config, 1)
    return "local commands; fixture scan/smoke/status evidence"


@operation("terraform-review-kit")
def terraform(root):
    tool = os.getenv("EPP_TERRAFORM") or shutil.which("terraform")
    if not tool:
        return "SKIPPED: Terraform binary unavailable"
    source = root / "root"
    source.mkdir()
    (source / "main.tf").write_text('resource "terraform_data" "sample" { input = "fixture" }\n')
    report = root / "report"
    report.mkdir(mode=0o700)
    config = {"directory": str(source), "reportDirectory": str(report), "terraform": tool,
              "limits": {"create": 1}}
    outcome = exercise(root, config)
    assert outcome["actions"] == {"create": 1}
    assert outcome["planSha256"] == hashlib.sha256((report / "review.tfplan").read_bytes()).hexdigest()
    exercise(root, config, 1)
    (report / "review.tfplan").unlink()
    exercise(root, config | {"limits": {"create": 0}}, 1)
    assert not (source / "terraform.tfstate").exists()
    return "real Terraform init, validate, plan and show; no state or provider resources"


@operation("argocd-sync-runbook")
def argocd(root):
    example = json.loads((ROOT / "examples/pass.json").read_text())
    tool = cli(root, {("app", "get", "demo", "--server", "argo.example.test", "-o", "json"): example})
    config = {"argocd": tool, "application": "demo", "server": "argo.example.test",
              "expectedRevision": example["expectedRevision"]}
    assert exercise(root, config)["health"] == "Healthy"
    exercise(root, config | {"expectedRevision": "b" * 40}, 1)
    exercise(root, config | {"application": "--insecure"}, 1)
    return "read-only Argo CD CLI protocol fixture"


@operation("helm-values-workbook")
def helm(root):
    tool = os.getenv("EPP_HELM") or shutil.which("helm")
    if not tool:
        return "SKIPPED: Helm binary unavailable"
    chart = ROOT / "integrations/chart"
    valid = write(root / "overlay.json", {"allowPrivilegeEscalation": False})
    invalid = write(root / "bad.json", {"allowPrivilegeEscalation": True})
    config = {"chart": str(chart), "namespace": "preview", "release": "demo", "helm": tool,
              "values": [valid]}
    assert exercise(root, config)["namespace"] == "preview"
    exercise(root, config | {"values": [valid, invalid]}, 1)
    return "real Helm lint and template; unsafe overlay rejected"


@operation("slo-alert-playbook")
def slo(root):
    good = json.loads((ROOT / "examples/pass.json").read_text())
    bad = json.loads((ROOT / "examples/fail.json").read_text())
    assert exercise(root, good)["severity"] == "normal"
    assert exercise(root, bad, 1)["severity"] == "page"
    exercise(root, good | {"short": {"requests": 0, "errors": 0}}, 1)
    return "normal, sustained burn and invalid request window fixtures"


@operation("data-freshness-workbook")
def freshness(root):
    import sqlite3

    database = root / "inventory.db"
    with sqlite3.connect(database) as connection:
        connection.executescript((ROOT / "integrations/partitions.sql").read_text())
        connection.execute("INSERT INTO partitions VALUES (?, ?, ?, ?)",
                           ("sales", "2026-01-01", "2026-01-01T11:45:00Z", 1000))
    config = {"database": str(database), "observedAt": "2026-01-01T12:00:00Z",
              "inventory": [{"dataset": "sales", "partition": "2026-01-01", "maxMinutes": 30,
                             "minimumRows": 900}]}
    checksum = hashlib.sha256(database.read_bytes()).digest()
    assert exercise(root, config)["partitions"][0]["findings"] == []
    exercise(root, config | {"observedAt": "2026-01-01T13:00:00Z"}, 1)
    exercise(root, config | {"inventory": [config["inventory"][0] | {"dataset": "' OR TRUE --"}]}, 1)
    assert hashlib.sha256(database.read_bytes()).digest() == checksum
    return "real read-only SQLite queries; stale and absent partitions, unchanged database digest"


@operation("model-evaluation-scorecard")
def model(root):
    rows = [{"actual": i, "baseline": i, "candidate": i, "cohort": cohort}
            for cohort in ("common", "rare") for i in (0, 1)]
    predictions = root / "predictions.json"
    config = {"predictions": write(predictions, rows), "dataset": "fixtures",
              "baselineModel": "v1", "candidateModel": "v2", "maxRegression": 0.1}
    assert exercise(root, config)["cohorts"]["rare"]["n"] == 2
    rows[-1]["candidate"] = 0
    write(predictions, rows)
    assert "rare" in exercise(root, config, 1)["failedCohorts"]
    return "paired binary predictions and cohort-specific regression rejection"


@operation("kubernetes-incident-notes")
def kubernetes(root):
    prefix = ("--context", "preview", "--namespace", "preview", "--request-timeout=10s")
    pod = json.loads((ROOT / "examples/pass.json").read_text())
    tool = cli(root, {
        (*prefix, "get", "pod", "demo", "-o", "json"): pod,
        (*prefix, "get", "events", "--field-selector", "involvedObject.kind=Pod,involvedObject.name=demo",
         "-o", "json"): {"items": [{"reason": "FailedScheduling", "message": "private data"}]},
        (*prefix, "get", "endpointslices", "-l", "kubernetes.io/service-name=api",
         "-o", "json"): {"items": [{"endpoints": [{"conditions": {"ready": True}}]}]},
        (*prefix, "get", "endpointslices", "-l", "kubernetes.io/service-name=empty",
         "-o", "json"): {"items": []},
    })
    config = {"kubectl": tool, "context": "preview", "namespace": "preview", "pod": "demo",
              "service": "api", "maxRestarts": 3}
    result = exercise(root, config)
    assert result["readyServiceEndpoints"] == 1 and "private data" not in json.dumps(result)
    exercise(root, config | {"service": "empty"}, 1)
    return "Kubernetes CLI protocol fixture; redacted events and no-endpoints rejection"


@operation("published-demo-0ce6b205")
def review(root):
    artifact = root / "artifact"
    artifact.write_bytes(b"reviewed")
    checksum = hashlib.sha256(artifact.read_bytes()).hexdigest()
    config = {"artifact": str(artifact), "digest": checksum, "scannedDigest": checksum,
              "approvedDigest": checksum, "seller": "seller", "reviewer": "reviewer", "publisher": "publisher",
              "scannedAt": now(), "approvedAt": now(), "scanPassed": True, "testsPassed": True,
              "version": "1.2.0"}
    assert exercise(root, config)["sha256"] == checksum
    exercise(root, config | {"publisher": " REVIEWER "}, 1)
    exercise(root, config | {"approvedAt": "2000-01-01T00:00:00Z"}, 1)
    artifact.write_bytes(b"changed")
    exercise(root, config, 1)
    return "real file digest; rejection of stale, conflicting and changed evidence"


@operation("seller-local-f542e0d57b")
def seller(root):
    artifact = root / "seller.zip"
    with ZipFile(artifact, "w") as archive:
        archive.writestr("README.md", "# Example package")
    config = {"archive": str(artifact), "sha256": hashlib.sha256(artifact.read_bytes()).hexdigest(),
              "version": "1.2.0"}
    first = subprocess.run([sys.executable, str(ROOT / "operate.py"), write(root / "seller.json", config)],
                           cwd=ROOT, text=True, capture_output=True, timeout=120)
    outcome = json.loads(first.stdout)
    assert outcome["structurePassed"] and first.returncode == (0 if outcome["malware"] == "clean" else 1), outcome
    with ZipFile(artifact, "w") as archive:
        archive.writestr("../escape.txt", "should not escape")
    exercise(root, config | {"sha256": hashlib.sha256(artifact.read_bytes()).hexdigest()}, 1)
    assert not (root.parent / "escape.txt").exists()
    return f"ZIP integrity and traversal; malware verdict: {outcome['malware']}"


if __name__ == "__main__":
    with TemporaryDirectory(prefix="package-operation-") as scratch:
        print(OPERATIONS[SLUG](Path(scratch)))
