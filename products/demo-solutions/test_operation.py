"""Exercise the operation from an extracted ZIP using isolated fixtures."""
import base64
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


def sign(root, authority, record):
    private = root / f"{authority}.key"
    public = root / f"{authority}.pem"
    signed = root / f"{authority}.json"
    if not private.exists():
        subprocess.run(["openssl", "genpkey", "-algorithm", "RSA", "-pkeyopt", "rsa_keygen_bits:2048",
                        "-out", str(private)], check=True, capture_output=True)
        public.write_bytes(subprocess.check_output(["openssl", "pkey", "-in", str(private), "-pubout"]))
    der = subprocess.check_output(["openssl", "pkey", "-pubin", "-in", str(public), "-outform", "DER"])
    signed.write_bytes(json.dumps(record, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode())
    signature = subprocess.check_output(["openssl", "dgst", "-sha256", "-sign", str(private), str(signed)])
    return ({"publicKey": str(public), "keySha256": hashlib.sha256(der).hexdigest(), "identity": authority},
            {"record": record, "signature": base64.b64encode(signature).decode()})


def dependency_evidence(root, config, checksum):
    sbom = root / "inventory.cdx.json"
    write(sbom, {"bomFormat": "CycloneDX", "specVersion": "1.6", "metadata": {"component": {
        "hashes": [{"alg": "SHA-256", "content": checksum}]
    }}, "components": []})
    scanned = now()
    record = {"kind": "dependency-scan", "artifactSha256": checksum,
              "sbomSha256": hashlib.sha256(sbom.read_bytes()).hexdigest(), "scanner": "test-scan",
              "scannedAt": scanned, "high": 0, "critical": 0}
    key, evidence = sign(root, "dependency", record)
    return config | {
        "releaseEvidence": {"sbom": str(sbom), **record},
        "trust": config.get("trust", {}) | {"dependencies": key},
        "signedEvidence": config.get("signedEvidence", {}) | {"dependencies": evidence},
    }


def build_evidence(root, config, checksum):
    record = {"kind": "build-provenance", "artifactSha256": checksum,
              "sourceRevision": "a" * 40, "builder": "test-builder", "builtAt": now()}
    pin, envelope = sign(root, "builder", record)
    return config | {"buildProvenance": record,
                     "trust": config["trust"] | {"builder": pin},
                     "signedEvidence": config["signedEvidence"] | {"builder": envelope}}


@operation("pipeline-release-checklist")
def release(root):
    project = root / "source"
    project.mkdir()
    (project / "__main__.py").write_text('print("healthy")\n')
    artifact = root / "artifact.pyz"
    build = [sys.executable, "-m", "zipapp", str(project), "-o", str(artifact)]
    subprocess.run(build, check=True)
    checksum = "sha256:" + hashlib.sha256(artifact.read_bytes()).hexdigest()
    worker = ROOT / "integrations/local-release.py"
    commands = {key: [sys.executable, str(worker), key, str(artifact)]
                for key in ("test", "scan", "smoke", "deploymentStatus")}
    commands["build"] = build
    approval = {"digest": checksum, "environment": "sandbox", "reviewer": "reviewer", "approvedAt": now(),
                "approvalId": f"test-{root.name}", "promotion": "local-digest-store"}
    trust, evidence = sign(root, "reviewer", {"kind": "promotion-approval", **approval, "publisher": "operator"})
    config = {"workspace": str(root), "artifact": str(artifact), "commands": commands,
              "environment": "sandbox", "publisher": "operator", "approval": approval,
              "trust": {"approval": trust}, "signedEvidence": {"approval": evidence}}
    assert len(exercise(root, config)["stages"]) == 5
    exercise(root, config | {"approval": approval | {"reviewer": " OPERATOR "}}, 1)
    commands["scan"] = [sys.executable, "-c", "print('{}')"]
    exercise(root, config, 1)
    commands["scan"] = [sys.executable, str(worker), "scan", str(artifact)]
    destination = root / "published"
    destination.mkdir(mode=0o700)
    gated = build_evidence(root, dependency_evidence(root, config, checksum.removeprefix("sha256:")),
                           checksum.removeprefix("sha256:"))
    ledger = {"approvalLedger": str(root / "approvals.sqlite")}
    if os.getenv("EPP_PG_SERVICE"):
        ledger = {"approvalPgService": os.environ["EPP_PG_SERVICE"]}
    gated |= ledger | {"promotionDirectory": str(destination)}
    unsigned = {key: value for key, value in gated.items() if key != "releaseEvidence"}
    exercise(root, unsigned, 1)
    incorrect = gated["buildProvenance"] | {"sourceRevision": "b" * 40}
    exercise(root, gated | {"buildProvenance": incorrect}, 1)
    result = exercise(root, gated)
    assert result["buildProvenance"]["sourceRevision"] == "a" * 40
    assert result["approvalConsumed"]
    assert (destination / result["promotedObject"]).read_bytes() == artifact.read_bytes()
    assert "already consumed" in exercise(root, gated, 1)["failure"]
    return f"real zipapp publication to private digest store; signed test evidence; {next(iter(ledger))} replay rejected"


@operation("terraform-review-kit")
def terraform(root):
    aks = ROOT / "integrations/aks"
    for profile in sorted((aks / "environments").glob("*.tfvars.json")):
        subprocess.run([sys.executable, str(aks / "check-network.py"), str(profile)], check=True, capture_output=True)
    production = json.loads((aks / "environments/production.tfvars.json").read_text())
    overlap = write(root / "overlap.json", production | {"pod_cidr": production["vnet_cidr"]})
    assert subprocess.run([sys.executable, str(aks / "check-network.py"), overlap],
                          capture_output=True).returncode == 1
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
    saved = config | {"savedPlan": str(report / "review.tfplan"), "expectedSha256": outcome["planSha256"]}
    assert exercise(root, saved | {"allowedResourceTypes": ["terraform_data"]})["backend"] == "external-saved-plan"
    assert "allowlist" in exercise(root, saved | {"allowedResourceTypes": []}, 1)["failure"]
    exercise(root, saved | {"expectedSha256": "0" * 64}, 1)
    exercise(root, saved | {"limits": {"cretae": 0}}, 1)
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
    command = [sys.executable, str(ROOT / "integrations/gitops/render-application.py"),
               "https://git.example.test/repo", "production"]
    manifest = json.loads(subprocess.check_output([*command, "a" * 40, "--previous", "b" * 40]))
    assert manifest["spec"]["source"]["targetRevision"] == "a" * 40
    assert subprocess.run([*command, "main"], capture_output=True).returncode == 2
    exercise(root, config | {"expectedRevision": "b" * 40}, 1)
    exercise(root, config | {"application": "--insecure"}, 1)
    assert "stale or absent" in " ".join(exercise(root, config | {"maximumReconcileAgeSeconds": 60}, 1)["findings"])
    example["status"]["operationState"] = {"phase": "Failed"}
    cli(root, {("app", "get", "demo", "--server", "argo.example.test", "-o", "json"): example})
    assert exercise(root, config, 1)["operation"] == "Failed"
    example["status"]["operationState"] = {"phase": "Succeeded"}
    example["status"]["resources"] = [{"status": "OutOfSync", "name": "internal"}]
    cli(root, {("app", "get", "demo", "--server", "argo.example.test", "-o", "json"): example})
    drift = exercise(root, config, 1)
    assert drift["driftCount"] == 1 and "internal" not in json.dumps(drift)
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
    overlays = ROOT / "integrations/profiles"
    for profile in sorted(overlays.glob("*.yaml")):
        rendered = subprocess.check_output([tool, "template", "demo", str(chart), "-f", str(profile)], text=True)
        assert "kind: Service" in rendered and '"kind": "Deployment"' in rendered
        assert "kind: ServiceAccount" in rendered and '"startupProbe"' in rendered
        assert ("kind: HorizontalPodAutoscaler" in rendered) == (profile.stem in {"staging", "production"})
    public = write(root / "tls.json", {"ingress": {"enabled": True, "host": "example.test",
                    "tlsSecret": "existing-tls", "className": "nginx"},
                    "networkPolicy": {"enabled": True, "ingressNamespaces": ["ingress"]}})
    output = subprocess.check_output([tool, "template", "demo", str(chart), "-f", public], text=True)
    assert "kind: Ingress" in output and "kind: NetworkPolicy" in output and "existing-tls" in output
    incomplete = write(root / "missing-tls.json", {"ingress": {"enabled": True}})
    assert subprocess.run([tool, "template", "demo", str(chart), "-f", incomplete], capture_output=True).returncode
    return "real Helm lint, four environment renders, TLS and ingress network policy, unsafe overlay rejected"


@operation("slo-alert-playbook")
def slo(root):
    good = json.loads((ROOT / "examples/pass.json").read_text())
    bad = json.loads((ROOT / "examples/fail.json").read_text())
    assert exercise(root, good)["severity"] == "normal"
    assert exercise(root, bad, 1)["severity"] == "page"
    exercise(root, good | {"short": {"requests": 0, "errors": 0}}, 1)
    promtool = os.getenv("EPP_PROMTOOL") or shutil.which("promtool")
    if promtool:
        subprocess.run([promtool, "test", "rules", str(ROOT / "integrations/latency-test.yml")],
                       capture_output=True, check=True, timeout=30)
        return "real promtool latency rule acceptance and snapshot burn policy"
    return "snapshot burn policy; SKIPPED: promtool unavailable"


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
    destination = root / "destination.db"
    shutil.copyfile(database, destination)
    assert exercise(root, config | {"destinationDatabase": str(destination)})["partitions"][0]["destinationRows"] == 1000
    with sqlite3.connect(destination) as connection:
        connection.execute("UPDATE partitions SET row_count=999")
    exercise(root, config | {"destinationDatabase": str(destination)}, 1)
    checksum = hashlib.sha256(database.read_bytes()).digest()
    assert exercise(root, config)["partitions"][0]["findings"] == []
    limits = config["inventory"][0] | {"maximumRows": 950}
    assert exercise(root, config | {"inventory": [limits]}, 1)["partitions"][0]["observedRows"] == 1000
    exercise(root, config | {"observedAt": "2026-01-01T13:00:00Z"}, 1)
    exercise(root, config | {"inventory": [config["inventory"][0] | {"dataset": "' OR TRUE --"}]}, 1)
    assert hashlib.sha256(database.read_bytes()).digest() == checksum
    export = root / "metadata.csv"
    header = "dataset,partition_id,completed_at,row_count\n"
    export.write_text(header + "sales,2026-01-01,2026-01-01T11:45:00Z,1000\n")
    policy = write(root / "policy.json", {key: config[key] for key in ("inventory", "observedAt")})
    command = [sys.executable, str(ROOT / "integrations/local-pipeline.py"), str(export), policy]
    for data, status, alert in [(export.read_text(), 0, None), (header, 1, "partition-freshness"),
                                ("unrecognized columns\n", 1, "partition-pipeline-failure")]:
        export.write_text(data)
        process = subprocess.run(command, capture_output=True, text=True, timeout=30)
        assert process.returncode == status and json.loads(process.stdout)["alert"] == alert
    published = root / "published.sqlite"
    command = [sys.executable, str(ROOT / "integrations/run-snapshot.py"), str(export), policy, str(published)]
    denied = subprocess.run(command, capture_output=True, text=True, timeout=30)
    assert denied.returncode == 1 and not published.exists()
    export.write_text(header + "sales,2026-01-01,2026-01-01T11:45:00Z,1000\n")
    result = subprocess.run(command, capture_output=True, text=True, timeout=30)
    assert result.returncode == 0 and json.loads(result.stdout)["published"]
    assert json.loads(result.stdout)["snapshotSha256"] == hashlib.sha256(published.read_bytes()).hexdigest()
    with sqlite3.connect(published) as snapshot:
        assert snapshot.execute("SELECT row_count FROM partitions").fetchone() == (1000,)
    assert subprocess.run(command, capture_output=True, timeout=30).returncode == 1
    return "real SQLite CSV pipeline; gated destination publication, malformed input and overwrite rejected"


@operation("model-evaluation-scorecard")
def model(root):
    labels = ["class-a", "class-b", "class-c"]
    rows = [{"actual": label, "baseline": label, "candidate": label, "cohort": cohort}
            for cohort in ("common", "rare") for label in labels]
    predictions = root / "predictions.json"
    config = {"predictions": write(predictions, rows), "dataset": "acceptance",
              "baselineModel": "v1", "candidateModel": "v2", "maxRegression": 0.4,
              "maxMacroRecallRegression": 0.2, "labels": labels, "minimumClassSupport": 1}
    digest = hashlib.sha256(predictions.read_bytes()).hexdigest()
    for name in ("baseline", "candidate"):
        artifact = root / f"{name}-model.json"
        artifact.write_text(json.dumps({"classLookup": name}))
        config.setdefault("modelArtifacts", {})[name] = {"path": str(artifact),
                                                        "sha256": hashlib.sha256(artifact.read_bytes()).hexdigest()}
    report = exercise(root, config | {"predictionsSha256": digest})
    assert report["modelSha256"]["baseline"] != report["modelSha256"]["candidate"]
    assert report["predictionsSha256"] == digest
    exercise(root, config | {"predictionsSha256": "0" * 64}, 1)
    assert report["cohorts"]["rare"]["n"] == 3 and report == exercise(root, config)
    rows[-1]["candidate"] = labels[0]
    write(predictions, rows)
    assert exercise(root, config, 1)["failedCohorts"] == ["rare"]
    rows[-1]["candidate"] = "undeclared"
    write(predictions, rows)
    exercise(root, config, 1)
    label_rows = [{"label": label, "features": [int(i == j) for j in range(3)], "cohort": "local"}
                  for i, label in enumerate(labels)]
    dataset = Path(write(root / "features.json", label_rows))
    spec = {"labels": labels, "weights": [[2, 0, 0], [0, 2, 0], [0, 0, 2]], "bias": [0, 0, 0]}
    model_path = Path(write(root / "linear.json", spec))
    pinned = {"path": str(model_path), "sha256": hashlib.sha256(model_path.read_bytes()).hexdigest()}
    inference = config | {"datasetPath": str(dataset), "datasetSha256": hashlib.sha256(dataset.read_bytes()).hexdigest(),
                          "modelArtifacts": {"baseline": pinned, "candidate": pinned}}
    config_path = root / "inference.json"
    command = [sys.executable, str(ROOT / "integrations/evaluate-models.py"), write(config_path, inference)]
    evidence = json.loads(subprocess.check_output(command))
    assert evidence["inferenceEngine"] == "linear-json-v1"
    assert evidence["cohorts"]["overall"]["candidateAccuracy"] == 1.0
    weak = Path(write(root / "weak.json", spec | {"bias": [3, 0, 0]}))
    inference["modelArtifacts"]["candidate"] = {"path": str(weak), "sha256": hashlib.sha256(weak.read_bytes()).hexdigest()}
    write(config_path, inference)
    rejected = subprocess.run(command, capture_output=True, text=True, timeout=30)
    assert rejected.returncode == 1 and json.loads(rejected.stdout)["decision"] == "hold"
    weak.write_text("{}")
    tampered = subprocess.run(command, capture_output=True, text=True, timeout=30)
    assert tampered.returncode == 1 and "Invalid model" in tampered.stdout
    return "real reproducible multiclass model inference; regression and artifact tampering rejected"


@operation("kubernetes-incident-notes")
def kubernetes(root):
    prefix = ("--context", "preview", "--namespace", "preview", "--request-timeout=10s")
    pod = json.loads((ROOT / "examples/pass.json").read_text())
    pod["spec"] = {"nodeName": "worker"}
    tool = cli(root, {
        ("--context", "preview", "--request-timeout=10s", "get", "node", "worker", "-o", "json"): {
            "status": {"conditions": [{"type": "Ready", "status": "True"},
                                      {"type": "MemoryPressure", "status": "True"}]}},
        (*prefix, "get", "pod", "demo", "-o", "json"): pod,
        (*prefix, "get", "statefulset", "cache", "-o", "json"): {
            "metadata": {"generation": 2}, "spec": {"replicas": 2},
            "status": {"observedGeneration": 2, "readyReplicas": 2, "updatedReplicas": 1,
                       "currentRevision": "old", "updateRevision": "new"},
        },
        (*prefix, "get", "deployment", "api", "-o", "json"): {
            "metadata": {"generation": 2}, "spec": {"replicas": 2},
            "status": {"observedGeneration": 1, "updatedReplicas": 1, "availableReplicas": 1},
        },
        (*prefix, "get", "events", "--field-selector", "involvedObject.kind=Pod,involvedObject.name=demo",
         "-o", "json"): {"items": [{"reason": "FailedScheduling", "message": "private data"}]},
        (*prefix, "get", "endpointslices", "-l", "kubernetes.io/service-name=api",
         "-o", "json"): {"items": [{"endpoints": [{"conditions": {"ready": True}}]}]},
        (*prefix, "get", "endpointslices", "-l", "kubernetes.io/service-name=empty",
         "-o", "json"): {"items": []},
        (*prefix, "logs", "demo", "--container", "api", "--tail=40", "--limit-bytes=16384"): "private log",
    })
    config = {"kubectl": tool, "context": "preview", "namespace": "preview", "pod": "demo",
              "service": "api", "maxRestarts": 3}
    result = exercise(root, config)
    assert result["readyServiceEndpoints"] == 1 and "private data" not in json.dumps(result)
    log_report = exercise(root, config | {"logContainer": "api"})
    assert log_report["logSample"]["sampleLines"] == 1 and "private log" not in json.dumps(log_report)
    assert exercise(root, config | {"deployment": "api"}, 1)["deployment"]["available"] == 1
    assert not exercise(root, config | {"statefulSet": "cache"}, 1)["statefulSet"]["revisionAligned"]
    assert exercise(root, config | {"includeNode": True}, 1)["nodeConditions"]["MemoryPressure"] == "True"
    exercise(root, config | {"service": "empty"}, 1)
    exercise(root, config | {"logContainer": "unrelated"}, 1)
    return "Kubernetes CLI protocol fixture; event/log redaction and no-endpoints rejection"


@operation("published-demo-0ce6b205")
def review(root):
    artifact = root / "artifact"
    artifact.write_bytes(b"reviewed")
    checksum = hashlib.sha256(artifact.read_bytes()).hexdigest()
    config = {"artifact": str(artifact), "digest": checksum, "scannedDigest": checksum,
              "approvedDigest": checksum, "seller": "seller", "reviewer": "reviewer", "publisher": "publisher",
              "scannedAt": now(), "approvedAt": now(), "scanPassed": True, "testsPassed": True,
              "version": "1.2.0", "releaseId": f"candidate-{root.name}"}
    common = {"digest": checksum, "version": config["version"], "releaseId": config["releaseId"]}
    scan_pin, scan = sign(root, "scanner", common | {"kind": "scan", "scannedAt": config["scannedAt"],
                                                    "scanPassed": True, "testsPassed": True})
    reviewer_pin, approval = sign(root, "reviewer", common | {
        "kind": "release-approval", "approvedAt": config["approvedAt"], "seller": config["seller"],
        "reviewer": config["reviewer"], "publisher": config["publisher"],
    })
    config["trust"] = {"scan": scan_pin, "approval": reviewer_pin}
    config["signedEvidence"] = {"scan": scan, "approval": approval}
    assert exercise(root, config)["authenticatedSources"] == ["scan", "approval"]
    exercise(root, config | {"signedEvidence": {"scan": scan, "approval": approval | {
        "signature": scan["signature"]}}}, 1)
    exercise(root, config | {"trust": {"scan": scan_pin, "approval": reviewer_pin | {
        "keySha256": scan_pin["keySha256"]}}}, 1)
    exercise(root, config | {"publisher": " REVIEWER "}, 1)
    exercise(root, config | {"approvedAt": "2000-01-01T00:00:00Z"}, 1)
    gated = build_evidence(root, dependency_evidence(root, config, checksum), checksum)
    gated["approvalLedger"] = str(root / "reviews.sqlite")
    if os.getenv("EPP_PG_SERVICE"):
        gated.pop("approvalLedger")
        gated["approvalPgService"] = os.environ["EPP_PG_SERVICE"]
    command = [sys.executable, str(ROOT / "operate.py"), write(root / "parallel-review.json", gated)]
    processes = [subprocess.Popen(command, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
                 for _ in range(2)]
    results = [(process, json.loads(process.communicate(timeout=40)[0])) for process in processes]
    assert sorted(process.returncode for process, _ in results) == [0, 1]
    assert any(report.get("approvalConsumed") for _, report in results)
    assert any("already consumed" in report.get("failure", "") for _, report in results)
    artifact.write_bytes(b"changed")
    exercise(root, config, 1)
    return "real OpenSSL signed test evidence and concurrent single-use review; forgery and stale evidence rejected"


@operation("seller-local-f542e0d57b")
def seller(root):
    artifact = root / "seller.zip"
    with ZipFile(artifact, "w") as archive:
        archive.writestr("README.md", "# Example package")
    config = {"archive": str(artifact), "sha256": hashlib.sha256(artifact.read_bytes()).hexdigest(),
              "version": "1.2.0"}
    if os.getenv("EPP_CLAM_SIGNATURES"):
        config["signatureDirectory"] = os.environ["EPP_CLAM_SIGNATURES"]
    first = subprocess.run([sys.executable, str(ROOT / "operate.py"), write(root / "seller.json", config)],
                           cwd=ROOT, text=True, capture_output=True, timeout=120)
    outcome = json.loads(first.stdout)
    assert outcome["structurePassed"] and first.returncode == (0 if outcome["malware"] == "clean" else 1), outcome
    assert outcome["memberSha256"] == {"README.md": hashlib.sha256(b"# Example package").hexdigest()}
    assert "member manifest" in exercise(root, config | {"expectedMembers": {}}, 1)["failure"]
    signed = dependency_evidence(root, config, config["sha256"])
    signed["releaseEvidence"]["high"] = 1
    assert "does not match" in exercise(root, signed, 1)["failure"]
    malware_evidence = outcome["malware"]
    if os.getenv("EPP_CLAM_SIGNATURES"):
        assert malware_evidence == "clean", outcome
        assert exercise(root, {key: value for key, value in config.items() if key != "signatureDirectory"}, 1)[
            "malware"] in {"signatures-unverified", "scanner-unavailable"}
        staging = root / "reviewed"
        command = [sys.executable, str(ROOT / "integrations/stage-package.py"),
                   write(root / "stage.json", config | {"expectedMembers": outcome["memberSha256"]}), str(staging)]
        assert json.loads(subprocess.check_output(command))["staged"]
        assert (staging / "contents" / "README.md").read_text() == "# Example package"
        assert (staging / "READY.json").is_file()
        assert subprocess.run(command, capture_output=True, timeout=100).returncode == 1
        # Standard harmless antivirus test string, never executed.
        eicar = "X5O!P%@AP[4" + chr(92) + "PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*"
        with ZipFile(artifact, "w") as archive:
            archive.writestr("eicar.txt", eicar)
        verdict = exercise(root, config | {"sha256": hashlib.sha256(artifact.read_bytes()).hexdigest()}, 1)
        assert verdict["malware"] == "detected"
        malware_evidence += " and EICAR detected"
    with ZipFile(artifact, "w") as archive:
        archive.writestr("../escape.txt", "should not escape")
    exercise(root, config | {"sha256": hashlib.sha256(artifact.read_bytes()).hexdigest()}, 1)
    assert not (root.parent / "escape.txt").exists()
    return f"ZIP integrity and traversal; malware verdict: {malware_evidence}"


if __name__ == "__main__":
    with TemporaryDirectory(prefix="package-operation-") as scratch:
        print(OPERATIONS[SLUG](Path(scratch)))
