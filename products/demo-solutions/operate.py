"""Operator workflows for v1.2 engineering packages. No cloud or cluster writes."""
import argparse
import base64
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
from tempfile import NamedTemporaryFile, TemporaryDirectory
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


def signed_record(config, authority, expected):
    # Trust pins are selected by the operator, never by an evidence producer.
    trusted = config["trust"][authority]
    envelope = config["signedEvidence"][authority]
    if authority == "approval":
        require(trusted["identity"] == expected["reviewer"], "Reviewer does not match the pinned approval identity")
    require(envelope["record"] == expected, f"{authority} evidence does not match the operation")
    key = Path(trusted["publicKey"]).resolve(strict=True)
    require(key.stat().st_size <= 16384, "Public key exceeds size limit")
    public_key = key.read_bytes()
    with TemporaryDirectory(prefix="review-signature-") as scratch:
        directory = Path(scratch)
        key_copy = directory / "public.pem"
        key_copy.write_bytes(public_key)
        der = run(["openssl", "pkey", "-pubin", "-in", str(key_copy), "-outform", "DER"])
        fingerprint = hashlib.sha256(der).hexdigest()
        require(fingerprint == trusted["keySha256"], f"{authority} public key does not match trust pin")
        record = directory / "record.json"
        record.write_bytes(json.dumps(expected, sort_keys=True, separators=(",", ":"), ensure_ascii=True).encode())
        signature = directory / "signature"
        signature.write_bytes(base64.b64decode(envelope["signature"], validate=True))
        run(["openssl", "dgst", "-sha256", "-verify", str(key_copy), "-signature", str(signature), str(record)])
    return fingerprint


def consume_approval(path, namespace, ticket, evidence):
    # Operator-owned local storage. The unique row resolves parallel consumption.
    path = Path(path)
    require(path.is_absolute() and not path.is_symlink()
            and not path.parent.stat().st_mode & 0o077,
            "Use an absolute ledger path inside a private operator-owned directory")
    with sqlite3.connect(path, timeout=5) as ledger:
        ledger.execute("""CREATE TABLE IF NOT EXISTS approval_consumption (
            namespace TEXT NOT NULL, ticket TEXT NOT NULL, digest TEXT NOT NULL,
            consumed_at TEXT NOT NULL, PRIMARY KEY (namespace, ticket)
        )""")
        cursor = ledger.execute("INSERT OR IGNORE INTO approval_consumption VALUES (?, ?, ?, ?)",
                                (namespace, safe_name(ticket), evidence, datetime.now(timezone.utc).isoformat()))
        require(cursor.rowcount == 1, "Approval was already consumed")


def claim_approval(config, namespace, ticket, evidence):
    storage = {"approvalLedger", "approvalPgService"} & config.keys()
    require(len(storage) <= 1, "Choose exactly one approval ledger backend")
    if "approvalLedger" in storage:
        consume_approval(config["approvalLedger"], namespace, ticket, evidence)
    if "approvalPgService" in storage:
        service = safe_name(config["approvalPgService"])
        variables = {"namespace": safe_name(namespace), "ticket": safe_name(ticket), "digest": evidence}
        argv = ["psql", "--no-psqlrc", "--no-password", "--tuples-only", "--no-align", "--quiet",
                "--dbname", f"service={service}", "--set=ON_ERROR_STOP=1"]
        argv.extend(f"--set={key}={value}" for key, value in variables.items())
        sql = """INSERT INTO release_gate.approval_consumption (namespace, ticket, digest)
            VALUES (:'namespace', :'ticket', :'digest')
            ON CONFLICT DO NOTHING RETURNING 1;"""
        result = subprocess.run(argv, input=sql, capture_output=True, text=True, timeout=15, check=False)
        require(result.returncode == 0, "Approval ledger unavailable or unauthorized")
        require(result.stdout.strip() == "1", "Approval was already consumed")
    return bool(storage)


def publish_local(artifact, directory, approved_digest):
    directory = Path(directory).resolve(strict=True)
    require(directory.is_dir() and not directory.stat().st_mode & 0o077,
            "Promotion destination must be a private directory")
    target = directory / approved_digest
    # Copy and verify privately. Publishing the verified inode is an atomic no-overwrite operation.
    with NamedTemporaryFile(dir=directory, prefix=".promotion-") as pending:
        with artifact.open("rb") as source:
            shutil.copyfileobj(source, pending)
        pending.flush()
        os.fsync(pending.fileno())
        require(digest(Path(pending.name)) == approved_digest, "Artifact changed during promotion")
        try:
            os.link(pending.name, target)
        except FileExistsError:
            raise ValueError("Approved digest already exists at the promotion destination") from None
    return target.name


def verify_release_evidence(config, artifact_digest):
    evidence = config["releaseEvidence"]
    sbom = Path(evidence["sbom"])
    require(sbom.stat().st_size <= MAX, "SBOM exceeds supported size")
    data = sbom.read_bytes()
    require(len(data) <= MAX, "SBOM exceeds supported size")
    sbom_hash = hashlib.sha256(data).hexdigest()
    document = json.loads(data)
    require(document["bomFormat"] == "CycloneDX" and document["specVersion"] in {"1.5", "1.6"},
            "Expected a supported CycloneDX SBOM")
    component = document["metadata"]["component"]
    require({"alg": "SHA-256", "content": artifact_digest} in component.get("hashes", []),
            "SBOM subject does not match the artifact")
    components = document["components"]
    require(isinstance(components, list), "SBOM components must be an array")
    scanned = evidence["scannedAt"]
    require(fresh(scanned, datetime.now(timezone.utc), 86400), "Vulnerability evidence is stale")
    record = {"kind": "dependency-scan", "artifactSha256": artifact_digest, "sbomSha256": sbom_hash,
              "scannedAt": scanned, "scanner": safe_name(evidence["scanner"]),
              "high": check.integer(evidence["high"]), "critical": check.integer(evidence["critical"])}
    pin = signed_record(config, "dependencies", record)
    require(record["critical"] == 0 and record["high"] <= check.integer(evidence.get("maximumHigh", 0)),
            "Dependency findings exceed the release policy")
    return {"sbomSha256": sbom_hash, "scanner": record["scanner"], "keySha256": pin}


def verify_build_provenance(config, artifact_digest, separate_from):
    evidence = config["buildProvenance"]
    commit = evidence["sourceRevision"]
    require(re.fullmatch(r"[a-f0-9]{40}|[a-f0-9]{64}", commit), "Build provenance requires an immutable revision")
    require(fresh(evidence["builtAt"], datetime.now(timezone.utc), 86400), "Build provenance is stale")
    record = {"kind": "build-provenance", "artifactSha256": artifact_digest,
              "sourceRevision": commit, "builder": safe_name(evidence["builder"]), "builtAt": evidence["builtAt"]}
    pin = signed_record(config, "builder", record)
    require(pin not in separate_from, "Build provenance requires an independent signer")
    return {"sourceRevision": commit, "builder": record["builder"]}


def release(config):
    approval = config["approval"]
    approval_key = signed_record(config, "approval", {**approval, "kind": "promotion-approval",
                                                       "publisher": config["publisher"]})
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
    promoted = None
    dependency = None
    if "releaseEvidence" in config:
        dependency = verify_release_evidence(config, verified.removeprefix("sha256:"))
        require(dependency["keySha256"] != approval_key, "Approval and dependency evidence require different keys")
    provenance = None
    if "buildProvenance" in config:
        provenance = verify_build_provenance(config, verified.removeprefix("sha256:"),
                                             {approval_key, (dependency or {}).get("keySha256")})
    if "promotionDirectory" in config:
        require(dependency is not None and bool({"approvalLedger", "approvalPgService"} & config.keys())
                and approval.get("promotion") == "local-digest-store",
                "Local publication requires signed promotion scope, dependency evidence and an approval ledger")
    consumed = claim_approval(config, "promotion", approval.get("approvalId"), verified)
    if "promotionDirectory" in config:
        promoted = publish_local(artifact, config["promotionDirectory"], verified.removeprefix("sha256:"))
    return {"buildProvenance": provenance, "promotedObject": promoted, "dependencyEvidence": dependency, "approvalConsumed": consumed, "stages": completed, "digest": verified, "environment": config["environment"],
            "decision": "eligible-for-reviewed-promotion", "onFailure": "hold; retain prior approved digest"}


def terraform(config):
    if "savedPlan" in config:
        plan = Path(config["savedPlan"]).resolve(strict=True)
        require(config["expectedSha256"] == digest(plan), "Saved plan does not match the reviewed fingerprint")
        source = Path(config["directory"]).resolve(strict=True)
        document = json.loads(run([config.get("terraform", "terraform"), "show", "-json", str(plan)], source))
        require(config["expectedSha256"] == digest(plan), "Saved plan changed while being inspected")
        return terraform_report(config, plan, document, "external-saved-plan")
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
    return terraform_report(config, plan, document, "disabled")


def terraform_report(config, plan, document, backend):
    counts = Counter("replace" if {"delete", "create"} <= set(item["change"]["actions"])
                     else "+".join(item["change"]["actions"]) for item in document.get("resource_changes", []))
    findings = check.check_terraform(document)
    if "allowedResourceTypes" in config:
        allowed = config["allowedResourceTypes"]
        require(isinstance(allowed, list) and all(isinstance(kind, str) and kind for kind in allowed),
                "Invalid allowed resource types")
        require(all(item["type"] in allowed for item in document.get("resource_changes", [])
                    if item["change"]["actions"] not in (["read"], ["no-op"])),
                "Plan changes a resource type outside the reviewed allowlist")
    if config.get("denyImports", True):
        require(not any(item["change"].get("importing") for item in document.get("resource_changes", [])),
                "Plan contains an import; use a separately reviewed reconciliation")
    for action, limit in config.get("limits", {}).items():
        require(action in {"no-op", "create", "update", "read", "replace", "delete"}, "Unknown action limit")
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
            "decision": "review-required", "backend": backend}


def argocd(config):
    application = safe_name(config["application"])
    server = safe_name(config["server"])
    tool = config.get("argocd", "argocd")
    status = json.loads(run([tool, "app", "get", application, "--server", server, "-o", "json"]))
    snapshot = status["status"]
    sync = snapshot["sync"]
    approved = config["expectedRevision"]
    findings = check.check_gitops({"status": snapshot, "expectedRevision": approved})
    operation_state = snapshot.get("operationState", {})
    operation = operation_state.get("phase")
    if "maximumReconcileAgeSeconds" in config:
        maximum = check.integer(config["maximumReconcileAgeSeconds"], 1)
        if not snapshot.get("reconciledAt") or not fresh(snapshot["reconciledAt"], datetime.now(timezone.utc), maximum):
            findings.append("Application reconciliation evidence is stale or absent")
    if operation in {"Error", "Failed", "Terminating"}:
        findings.append("Application operation failed or is terminating")
    resources = Counter(item.get("status", "Unknown") for item in snapshot.get("resources", []))
    drift_count = resources["OutOfSync"]
    if drift_count:
        findings.append("Managed resources report drift")
    conditions = sorted({item["type"] for item in snapshot.get("conditions", []) if IDENTIFIER.fullmatch(item["type"])})
    return {"passed": not findings, "findings": findings, "revision": sync["revision"],
            "sync": sync["status"], "health": snapshot["health"]["status"],
            "operation": operation, "resourceStatus": dict(resources), "driftCount": drift_count, "conditionTypes": conditions,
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
            if row is not None and "maximumRows" in target:
                require(check.integer(target["maximumRows"]) >= check.integer(target["minimumRows"]),
                        "Maximum row threshold cannot be below the minimum")
                if row[1] > target["maximumRows"]:
                    findings.append("Partition exceeds the configured row-count budget")
            results.append({"dataset": dataset, "partition": partition,
                            "observedRows": None if row is None else row[1], "findings": findings})
    require(bool(results), "Dataset inventory is empty")
    if "destinationDatabase" in config:
        destination = Path(config["destinationDatabase"]).resolve(strict=True)
        require(not destination.samefile(database), "Compare independent source and destination snapshots")
        with sqlite3.connect(destination.as_uri() + "?mode=ro", uri=True) as connection:
            connection.execute("PRAGMA query_only=ON")
            for result in results:
                row = connection.execute("SELECT row_count FROM partitions WHERE dataset=? AND partition_id=?",
                                         (result["dataset"], result["partition"])).fetchone()
                result["destinationRows"] = None if row is None else row[0]
                if row is None or result["observedRows"] != row[0]:
                    result["findings"].append("Source and destination partition counts differ")
    return {"passed": not any(row["findings"] for row in results), "partitions": results}


def model(config):
    predictions = Path(config["predictions"])
    require(predictions.stat().st_size <= MAX, "Predictions exceed 8 MiB")
    payload = predictions.read_bytes()
    require(len(payload) <= MAX, "Predictions exceed 8 MiB")
    evidence_digest = hashlib.sha256(payload).hexdigest()
    require(config.get("predictionsSha256", evidence_digest) == evidence_digest,
            "Predictions do not match the reviewed digest")
    records = json.loads(payload)
    require(isinstance(records, list) and 1 <= len(records) <= 10000, "Expected 1–10000 paired predictions")
    require(bool(config["dataset"]) and bool(config["baselineModel"]) and bool(config["candidateModel"]),
            "Dataset and both model versions are required")
    labels = config.get("labels", [0, 1])
    require(isinstance(labels, list) and 2 <= len(labels) <= 100
            and all(type(label) in (str, int) for label in labels)
            and len(set(labels)) == len(labels), "Expected 2–100 distinct string or integer class labels")
    label_set = set(labels)
    cohorts = defaultdict(list)
    for row in records:
        require(all(type(row[key]) in (str, int) and row[key] in label_set
                    for key in ("actual", "baseline", "candidate")), "Prediction contains an undeclared label")
        cohort = safe_name(row["cohort"])
        require(cohort != "overall", "Cohort name overall is reserved")
        cohorts["overall"].append(row)
        cohorts[cohort].append(row)

    regression = check.ratio(config["maxRegression"])
    recall_regression = check.ratio(config.get("maxMacroRecallRegression", regression))
    minimum = check.integer(config.get("minimumCohortSize", 2), 1)
    min_class = check.integer(config.get("minimumClassSupport", 0))
    rng = random.Random(42)
    scores, failures = {}, []
    for name, rows in sorted(cohorts.items()):
        support = Counter(row["actual"] for row in rows)
        baseline = Counter(row["actual"] for row in rows if row["actual"] == row["baseline"])
        candidate = Counter(row["actual"] for row in rows if row["actual"] == row["candidate"])
        deltas = [int(row["actual"] == row["candidate"]) - int(row["actual"] == row["baseline"]) for row in rows]
        delta = sum(deltas) / len(rows)
        baseline_recall = sum(baseline[label] / count for label, count in support.items()) / len(support)
        candidate_recall = sum(candidate[label] / count for label, count in support.items()) / len(support)
        samples = sorted(sum(rng.choices(deltas, k=len(deltas))) / len(deltas) for _ in range(100))
        scores[name] = {
            "n": len(rows), "baselineAccuracy": baseline.total() / len(rows),
            "candidateAccuracy": candidate.total() / len(rows), "pairedAccuracyDelta": delta,
            "baselineMacroRecall": baseline_recall, "candidateMacroRecall": candidate_recall,
            "exploratoryBootstrap95": [samples[2], samples[97]],
            "classes": [{"label": label, "support": support[label],
                         "baselineCorrect": baseline[label], "candidateCorrect": candidate[label]} for label in labels],
        }
        if (len(rows) < minimum or any(support[label] < min_class for label in labels)
                or delta < -regression - 1e-12 or candidate_recall - baseline_recall < -recall_regression - 1e-12):
            failures.append(name)
    model_digests = {}
    if "modelArtifacts" in config:
        require(set(config["modelArtifacts"]) == {"baseline", "candidate"}, "Both model artifacts are required")
        for name, artifact in config["modelArtifacts"].items():
            actual = digest(Path(artifact["path"]))
            require(actual == artifact["sha256"], "Model artifact digest is inconsistent")
            model_digests[name] = actual
    return {"modelSha256": model_digests, "passed": not failures, "dataset": config["dataset"], "baselineModel": config["baselineModel"],
            "candidateModel": config["candidateModel"], "predictionsSha256": evidence_digest, "cohorts": scores, "failedCohorts": failures}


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
    rollout = None
    if "deployment" in config:
        deployment = json.loads(run([*base, "get", "deployment", safe_name(config["deployment"]), "-o", "json"]))
        desired = check.integer(deployment["spec"].get("replicas", 1))
        observed = deployment.get("status", {})
        rollout = {
            "desired": desired, "updated": observed.get("updatedReplicas", 0),
            "available": observed.get("availableReplicas", 0),
            "observedGeneration": observed.get("observedGeneration", 0),
        }
        if (rollout["observedGeneration"] != deployment["metadata"]["generation"]
                or rollout["available"] != desired or rollout["updated"] != desired):
            findings.append("Deployment rollout is incomplete")
    stateful = None
    if "statefulSet" in config:
        resource = json.loads(run([*base, "get", "statefulset", safe_name(config["statefulSet"]), "-o", "json"]))
        desired = check.integer(resource["spec"].get("replicas", 1))
        status = resource.get("status", {})
        stateful = {"desired": desired, "ready": status.get("readyReplicas", 0),
                    "updated": status.get("updatedReplicas", 0),
                    "revisionAligned": bool(status.get("currentRevision"))
                    and status["currentRevision"] == status.get("updateRevision")}
        if (status.get("observedGeneration") != resource["metadata"]["generation"]
                or (desired and not stateful["revisionAligned"])
                or stateful["ready"] != desired or stateful["updated"] != desired):
            findings.append("StatefulSet rollout is incomplete")
    node_health = None
    if config.get("includeNode", False):
        node = pod_data.get("spec", {}).get("nodeName")
        if not node:
            findings.append("Pod has not been scheduled onto a node")
        else:
            node_data = json.loads(run([tool, "--context", config["context"], "--request-timeout=10s",
                                        "get", "node", safe_name(node), "-o", "json"]))
            monitored = {"Ready", "MemoryPressure", "DiskPressure", "PIDPressure", "NetworkUnavailable"}
            node_health = {item["type"]: item["status"] for item in node_data.get("status", {}).get("conditions", [])
                           if item["type"] in monitored and item["status"] in {"True", "False", "Unknown"}}
            if node_health.get("Ready") != "True" or any(status != "False" for key, status in node_health.items()
                                                         if key != "Ready"):
                findings.append("Node health or scheduling conditions require investigation")
    logs = None
    if "logContainer" in config:
        container = safe_name(config["logContainer"])
        require(any(item["name"] == container for item in pod_data["status"]["containerStatuses"]),
                "Log container is not present in the observed Pod")
        sample = run([*base, "logs", pod, "--container", container, "--tail=40", "--limit-bytes=16384"])
        logs = {"container": container, "sampleBytes": len(sample), "sampleLines": len(sample.splitlines()),
                "sha256": hashlib.sha256(sample).hexdigest()}
    return {"passed": not findings, "findings": findings, "eventReasons": dict(reasons),
            "readyServiceEndpoints": services, "deployment": rollout, "statefulSet": stateful, "logSample": logs, "nodeConditions": node_health,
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
    common = {"digest": actual, "version": config["version"], "releaseId": safe_name(config["releaseId"])}
    require(stamp(config["scannedAt"]) <= stamp(config["approvedAt"]), "Approval predates evidence")
    signatures = [
        signed_record(config, "scan", common | {"kind": "scan", "scannedAt": config["scannedAt"],
                                              "scanPassed": True, "testsPassed": True}),
        signed_record(config, "approval", common | {"kind": "release-approval", "approvedAt": config["approvedAt"],
                                                   "seller": config["seller"], "reviewer": config["reviewer"],
                                                   "publisher": config["publisher"]}),
    ]
    require(len(set(signatures)) == 2, "Scan and approval must use different trusted keys")
    dependency = None
    if "releaseEvidence" in config:
        dependency = verify_release_evidence(config, actual)
        require(dependency["keySha256"] not in signatures, "Dependency evidence requires an independent key")
    provenance = None
    if "buildProvenance" in config:
        provenance = verify_build_provenance(config, actual, {*signatures, (dependency or {}).get("keySha256")})
    consumed = claim_approval(config, "release-review", common["releaseId"], actual)
    return {"buildProvenance": provenance, "dependencyEvidence": dependency, "approvalConsumed": consumed, "authenticatedSources": ["scan", "approval"], "releaseId": common["releaseId"],
            "releaseVersion": config["version"], "sha256": actual, "reviewer": config["reviewer"],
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
    member_hashes = {}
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
            member_hashes[path.as_posix()] = hashlib.sha256(data).hexdigest()
    require(not any(any(parent.as_posix().casefold() in filenames for parent in PurePosixPath(name).parents)
                    for name in member_hashes), "ZIP contains conflicting file and directory names")
    if "expectedMembers" in config:
        require(config["expectedMembers"] == member_hashes, "ZIP contents do not match the reviewed member manifest")
    dependency = verify_release_evidence(config, actual) if "releaseEvidence" in config else None
    scanner = shutil.which("clamscan")
    result = "scanner-unavailable"
    if scanner:
        database = config.get("signatureDirectory")
        signature = None
        if database and (sigtool := shutil.which("sigtool")):
            official = [Path(database).resolve(strict=True) / f"{name}.cvd" for name in ("main", "daily", "bytecode")]
            if all(path.is_file() and not path.is_symlink() for path in official):
                metadata = [run([sigtool, f"--info={path}"], allowed=(0, 1, 2)) for path in official]
                if all(b"Verification OK." in info for info in metadata):
                    date = re.search(rb"^Build time: (.+)$", metadata[1], re.MULTILINE)
                    if date:
                        try:
                            signature = datetime.strptime(date[1].decode("ascii"), "%d %b %Y %H:%M %z")
                        except ValueError:
                            pass
        now = datetime.now(timezone.utc)
        if signature and 0 <= (now - signature).total_seconds() <= 7 * 86400:
            official_args = [f"--database={path}" for path in official]
            check_result = subprocess.run(
                [scanner, *official_args, "--no-summary", "--alert-exceeds-max=yes", "--max-filesize=8M", "--max-scansize=16M", "--", str(artifact.resolve())],
                stdin=subprocess.DEVNULL, capture_output=True, timeout=90, check=False)
            result = {0: "clean", 1: "detected"}.get(check_result.returncode, "scanner-error")
        else:
            result = "signatures-unverified"
    require(digest(artifact) == actual, "Artifact changed during validation")
    return {"passed": result == "clean", "structurePassed": True, "version": config["version"],
            "sha256": actual, "files": sorted(filenames), "memberSha256": member_hashes, "malware": result, "dependencyEvidence": dependency}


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
