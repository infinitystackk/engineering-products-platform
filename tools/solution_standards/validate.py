#!/usr/bin/env python3
"""Validate solution metadata and emit evidence without running package-supplied commands."""

import argparse
import hashlib
import json
import re
import sys
import zipfile
from pathlib import Path, PurePosixPath

REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPOSITORY_ROOT))
from tools.solution_standards.checks import run_checks, summarize
from tools.solution_standards.checks.malware import scan_artifacts
from tools.solution_standards.checks.package import validate_zip

SCHEMA_PATH = REPOSITORY_ROOT / "shared/schemas/engineering-solution.v1.schema.json"
AI_DATA_DOMAINS = {"aiops", "mlops", "llmops", "dataops"}
SUPPORTED_DOMAINS = AI_DATA_DOMAINS | {"devops"}
STATUSES = {"PLANNED", "IN_DEVELOPMENT", "IMPLEMENTED", "LOCALLY_TESTED", "PACKAGE_VALIDATED",
            "INTEGRATION_TESTED", "READY_FOR_REVIEW", "APPROVED", "PUBLISHED", "PRODUCTION_VERIFIED"}
STATUS_RANK = {name: index for index, name in enumerate(
    ["PLANNED", "IN_DEVELOPMENT", "IMPLEMENTED", "LOCALLY_TESTED", "PACKAGE_VALIDATED",
     "INTEGRATION_TESTED", "READY_FOR_REVIEW", "APPROVED", "PUBLISHED", "PRODUCTION_VERIFIED"])}


class ValidationError(ValueError):
    pass


def _matches_type(value, expected):
    choices = expected if isinstance(expected, list) else [expected]
    for choice in choices:
        if choice == "object" and isinstance(value, dict): return True
        if choice == "array" and isinstance(value, list): return True
        if choice == "string" and isinstance(value, str): return True
        if choice == "boolean" and isinstance(value, bool): return True
        if choice == "integer" and isinstance(value, int) and not isinstance(value, bool): return True
        if choice == "number" and isinstance(value, (int, float)) and not isinstance(value, bool): return True
        if choice == "null" and value is None: return True
    return False


def _resolve_ref(reference, schema):
    if not reference.startswith("#/"):
        raise ValidationError(f"unsupported non-local schema reference: {reference}")
    current = schema
    for part in reference[2:].split("/"):
        current = current[part.replace("~1", "/").replace("~0", "~")]
    return current


def _validate_schema(value, rules, root_schema, path="$"):
    if "$ref" in rules:
        _validate_schema(value, _resolve_ref(rules["$ref"], root_schema), root_schema, path)
    expected = rules.get("type")
    if expected is not None and not _matches_type(value, expected):
        raise ValidationError(f"{path}: expected {expected}")
    if "enum" in rules and value not in rules["enum"]:
        raise ValidationError(f"{path}: value is outside the allowed set")
    if "pattern" in rules and isinstance(value, str) and re.search(rules["pattern"], value) is None:
        raise ValidationError(f"{path}: value does not match the required pattern")
    if "minLength" in rules and len(value) < rules["minLength"]:
        raise ValidationError(f"{path}: string is shorter than {rules['minLength']} characters")
    if "maxLength" in rules and len(value) > rules["maxLength"]:
        raise ValidationError(f"{path}: string is longer than {rules['maxLength']} characters")
    if isinstance(value, dict):
        if len(value) < rules.get("minProperties", 0):
            raise ValidationError(f"{path}: object has too few properties")
        missing = set(rules.get("required", [])) - set(value)
        if missing:
            raise ValidationError(f"{path}: missing required properties: {', '.join(sorted(missing))}")
        properties = rules.get("properties", {})
        if rules.get("additionalProperties") is False:
            unknown = set(value) - set(properties)
            if unknown:
                raise ValidationError(f"{path}: unknown properties: {', '.join(sorted(unknown))}")
        for name, child in properties.items():
            if name in value:
                _validate_schema(value[name], child, root_schema, f"{path}.{name}")
    if isinstance(value, list):
        if len(value) < rules.get("minItems", 0):
            raise ValidationError(f"{path}: array has too few items")
        if rules.get("uniqueItems") and len(value) != len({json.dumps(item, sort_keys=True) for item in value}):
            raise ValidationError(f"{path}: array items must be unique")
        item_rules = rules.get("items")
        if item_rules:
            for index, item in enumerate(value):
                _validate_schema(item, item_rules, root_schema, f"{path}[{index}]")


def _safe_file_reference(reference, package_root, repository_root=None):
    candidate = Path(reference)
    if candidate.is_absolute() or ".." in candidate.parts:
        raise ValidationError(f"unsafe file reference: {reference}")
    search_roots = (package_root, repository_root) if repository_root is not None else (package_root,)
    for root in search_roots:
        resolved_root = root.resolve()
        raw = resolved_root / candidate
        cursor = resolved_root
        has_symlink = False
        for component in candidate.parts:
            cursor = cursor / component
            if cursor.is_symlink():
                has_symlink = True
                break
        if has_symlink:
            continue
        resolved = raw.resolve()
        if resolved.is_relative_to(resolved_root) and resolved.is_file():
            return resolved
    raise ValidationError(f"referenced file does not exist: {reference}")


def _verify_archive(archive_path, checksum_path):
    if not archive_path or not checksum_path:
        raise ValidationError("package verification requires an archive and checksum file")
    archive_path = Path(archive_path)
    checksum_path = Path(checksum_path)
    if not archive_path.is_file() or archive_path.is_symlink():
        raise ValidationError("package archive must be a regular file")
    if not checksum_path.is_file() or checksum_path.is_symlink():
        raise ValidationError("checksum inventory must be a regular file")
    hasher = hashlib.sha256()
    with archive_path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            hasher.update(block)
    digest = hasher.hexdigest()
    entries = []
    for line in checksum_path.read_text(encoding="ascii").splitlines():
        parts = line.split()
        if len(parts) == 2 and parts[1] == archive_path.name:
            entries.append(parts[0].lower())
    if entries != [digest]:
        raise ValidationError(f"package checksum inventory does not contain exactly the archive digest for {archive_path.name}")
    return digest


def _verify_sbom(sbom_path, checksum_path, manifest, archive_digest, archive_path):
    if not sbom_path:
        raise ValidationError("manifest declares a generated SBOM but no SBOM file was provided")
    sbom_path = Path(sbom_path)
    checksum_path = Path(checksum_path)
    if sbom_path.is_symlink() or not sbom_path.is_file():
        raise ValidationError("SBOM must be a regular file")
    document = json.loads(sbom_path.read_text(encoding="utf-8"))
    if document.get("spdxVersion") != "SPDX-2.3":
        raise ValidationError("SBOM must use SPDX-2.3")
    packages = document.get("packages")
    if not isinstance(packages, list) or len(packages) != 1:
        raise ValidationError("SBOM must describe exactly one product package")
    package = packages[0]
    if package.get("name") != manifest.get("slug") or package.get("versionInfo") != manifest.get("version"):
        raise ValidationError("SBOM package identity does not match PRODUCT.json")
    checksums = package.get("checksums", [])
    if not any(item.get("algorithm") == "SHA256" and item.get("checksumValue") == archive_digest for item in checksums):
        raise ValidationError("SBOM does not contain the verified product archive checksum")
    files = document.get("files")
    if not isinstance(files, list) or not files:
        raise ValidationError("SBOM must enumerate packaged files")
    inventory = {}
    for item in files:
        file_name = item.get("fileName")
        if not isinstance(file_name, str) or not file_name.startswith("/") or "\\" in file_name:
            raise ValidationError("SBOM file inventory contains missing or duplicate file names")
        relative_name = file_name[1:]
        if not relative_name or ".." in PurePosixPath(relative_name).parts or relative_name in inventory:
            raise ValidationError("SBOM file inventory contains missing, unsafe or duplicate file names")
        checksums = [checksum.get("checksumValue") for checksum in item.get("checksums", [])
                     if checksum.get("algorithm") == "SHA256" and
                     isinstance(checksum.get("checksumValue"), str) and
                     re.fullmatch(r"[a-f0-9]{64}", checksum["checksumValue"])]
        if len(checksums) != 1:
            raise ValidationError(f"SBOM file entry is missing SHA-256: {file_name}")
        inventory[relative_name] = checksums[0]
    archive_files = {}
    with zipfile.ZipFile(archive_path, "r") as bundle:
        for entry in bundle.infolist():
            if entry.is_dir():
                continue
            if not entry.filename.startswith(manifest["slug"] + "/"):
                raise ValidationError(f"package entry is outside its product root: {entry.filename}")
            if entry.filename in archive_files:
                raise ValidationError(f"package archive contains a duplicate file entry: {entry.filename}")
            archive_files[entry.filename] = hashlib.sha256(bundle.read(entry)).hexdigest()
    if inventory != archive_files:
        raise ValidationError("SBOM file inventory does not exactly match packaged archive files and SHA-256 values")
    sbom_digest = hashlib.sha256(sbom_path.read_bytes()).hexdigest()
    entries = []
    for line in checksum_path.read_text(encoding="ascii").splitlines():
        parts = line.split()
        if len(parts) == 2 and parts[1] == sbom_path.name:
            entries.append(parts[0].lower())
    if entries != [sbom_digest]:
        raise ValidationError("checksum inventory does not contain exactly the SBOM digest")
    return {"sha256": sbom_digest, "fileCount": len(files), "spdxVersion": document["spdxVersion"]}


def validate_solution_product(package_root, repository_root, verification="manifest", archive_path=None,
                              checksum_path=None, sbom_path=None, *, clean_install=False):
    package_root = Path(package_root).resolve()
    repository_root = Path(repository_root).resolve()
    manifest_path = package_root / "PRODUCT.json"
    if not manifest_path.is_file() or manifest_path.is_symlink():
        raise ValidationError("PRODUCT.json must be a regular file")
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    schema = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))
    if manifest.get("manifestSchemaVersion") != "1.0":
        raise ValidationError("manifestSchemaVersion must be 1.0")
    domains = manifest.get("domains")
    if not isinstance(domains, dict) or not domains or not set(domains).issubset(SUPPORTED_DOMAINS):
        raise ValidationError("domains must be a non-empty mapping of supported solution domains")
    if manifest.get("slug") == "engineering-ai-data" and set(domains) != AI_DATA_DOMAINS:
        raise ValidationError("Engineering AI & Data must define exactly aiops, mlops, llmops, and dataops")
    for domain, details in domains.items():
        if not isinstance(details, dict) or details.get("status") not in STATUSES or not isinstance(details.get("solutions"), list):
            raise ValidationError(f"domains.{domain} must declare a lifecycle status and solution ID list")
    solutions = manifest.get("solutions")
    if not isinstance(solutions, list) or not solutions:
        raise ValidationError("solutions must contain at least one executable solution record")

    ids = []
    referenced_files = set()
    for index, solution in enumerate(solutions):
        _validate_schema(solution, schema, schema, f"$.solutions[{index}]")
        if solution["productId"] != manifest.get("slug"):
            raise ValidationError(f"$.solutions[{index}].productId must match PRODUCT.json slug")
        if solution["domain"] not in domains:
            raise ValidationError(f"$.solutions[{index}].domain is not a declared product domain")
        ids.append(solution["id"])
        status = solution["status"]
        evidence = solution["verification"]
        if STATUS_RANK[status] >= STATUS_RANK["PACKAGE_VALIDATED"] and (verification != "package-validated" or not clean_install):
            raise ValidationError(f"solution {solution['id']} claims {status} without this run's extracted-package evidence")
        if STATUS_RANK[status] >= STATUS_RANK["LOCALLY_TESTED"] and evidence["sourceTests"] != "PASS":
            raise ValidationError(f"solution {solution['id']} claims {status} without passing source-test evidence")
        if STATUS_RANK[status] >= STATUS_RANK["PACKAGE_VALIDATED"] and evidence["packageTests"] != "PASS":
            raise ValidationError(f"solution {solution['id']} claims {status} without passing package-test evidence")
        if STATUS_RANK[status] >= STATUS_RANK["INTEGRATION_TESTED"] and evidence["integration"] not in ("PASS", "NOT_APPLICABLE"):
            raise ValidationError(f"solution {solution['id']} claims {status} without integration evidence")
        if STATUS_RANK[status] >= STATUS_RANK["READY_FOR_REVIEW"]:
            if evidence["securityScan"] != "PASS":
                raise ValidationError(f"solution {solution['id']} cannot be review-ready without a recorded security scan")
            if solution["package"]["sbomStatus"] != "generated":
                raise ValidationError(f"solution {solution['id']} cannot be review-ready without an SBOM")
        if status == "PRODUCTION_VERIFIED" and evidence["externalDeployment"] != "PASS":
            raise ValidationError(f"solution {solution['id']} cannot claim production verification without deployment evidence")
        package_refs = [solution["entrypoint"], *solution["documentation"], *solution["testFiles"],
                        *solution["infrastructure"]["files"], *solution["monitoring"]["assets"]]
        if solution["configuration"]["schemaPath"]:
            package_refs.append(solution["configuration"]["schemaPath"])
        for reference in package_refs:
            _safe_file_reference(reference, package_root)
            referenced_files.add(reference)
        if solution["infrastructure"]["status"] == "implemented" and not solution["infrastructure"]["files"]:
            raise ValidationError(f"solution {solution['id']} declares implemented infrastructure without files")
        if solution["monitoring"]["status"] == "implemented" and not solution["monitoring"]["assets"]:
            raise ValidationError(f"solution {solution['id']} declares implemented monitoring without assets")
        for pipeline_name, pipeline in solution["pipelines"].items():
            if pipeline["status"] == "implemented" and not pipeline["files"]:
                raise ValidationError(f"solution {solution['id']} declares {pipeline_name} without pipeline files")
            if pipeline["status"] == "implemented" and not pipeline.get("scope", "").strip():
                raise ValidationError(f"solution {solution['id']} must state what its {pipeline_name} pipeline actually does")
            if pipeline["status"] == "not-applicable" and not pipeline["notApplicableReason"].strip():
                raise ValidationError(f"solution {solution['id']} must explain why {pipeline_name} is not applicable")
            for reference in pipeline["files"]:
                _safe_file_reference(reference, package_root, repository_root)
                referenced_files.add(reference)
    if len(ids) != len(set(ids)):
        raise ValidationError("solution IDs must be unique within the product")
    for domain, details in domains.items():
        actual = sorted(solution["id"] for solution in solutions if solution["domain"] == domain)
        declared = sorted(details["solutions"])
        if actual != declared:
            raise ValidationError(f"domains.{domain}.solutions does not match executable solution records")
        if not actual and details["status"] != "PLANNED":
            raise ValidationError(f"empty domain {domain} must remain PLANNED")
        if actual and details["status"] == "PLANNED":
            raise ValidationError(f"domain {domain} has solutions and cannot remain PLANNED")

    digest = _verify_archive(archive_path, checksum_path) if verification == "package-validated" else None
    sbom = None
    if solutions[0]["package"]["sbomStatus"] == "generated" and verification == "package-validated":
        sbom = _verify_sbom(sbom_path, checksum_path, manifest, digest, archive_path)
    rule_checks = [
        {"rule": "solution-schema", "status": "PASS", "evidence": "shared/schemas/engineering-solution.v1.schema.json"},
        {"rule": "domain-to-solution-index", "status": "PASS", "evidence": "PRODUCT.json#domains"},
        {"rule": "referenced-source-tests-docs-and-pipelines", "status": "PASS", "evidence": sorted(referenced_files)},
    ]
    if verification == "package-validated":
        rule_checks.extend([
            {"rule": "source-tests-and-package-smoke", "status": "PASS" if clean_install else "NOT_RUN", "evidence": "products/package_delivery.py completed extracted-package test and smoke steps" if clean_install else "Extracted-package test evidence was not supplied."},
            {"rule": "artifact-checksum", "status": "PASS", "evidence": {"sha256": digest, "archive": Path(archive_path).name}},
            {"rule": "sbom", "status": "PASS", "evidence": sbom} if sbom else {"rule": "sbom", "status": "NOT_IMPLEMENTED", "evidence": "No SPDX artifact was verified."},
        ])
    else:
        rule_checks.append({"rule": "source-tests-and-package-smoke", "status": "NOT_RUN", "evidence": "Run the repository package verifier to establish execution evidence."})
    rule_checks.extend([
        *([] if verification == "package-validated" and sbom else [{"rule": "sbom", "status": "NOT_VERIFIED" if solutions[0]["package"]["sbomStatus"] == "generated" else "NOT_IMPLEMENTED", "evidence": solutions[0]["package"]["sbomReference"]}]),
        {"rule": "malware-scan", "status": "NOT_SCANNED" if any(item["verification"]["securityScan"] == "NOT_SCANNED" for item in solutions) else "PASS", "evidence": "No configured scanner result is asserted unless the manifest contains a scan result."},
        {"rule": "external-cloud-deployment", "status": "NOT_VERIFIED" if any(item["verification"]["externalDeployment"] == "NOT_VERIFIED" for item in solutions) else "NOT_APPLICABLE", "evidence": "Only native cloud execution can change this result."},
    ])
    return {
        "reportSchemaVersion": "1.0",
        "productId": manifest["slug"],
        "productVersion": manifest["version"],
        "verificationLevel": ("PACKAGE_VALIDATED" if clean_install else "PACKAGE_INCOMPLETE") if verification == "package-validated" else "MANIFEST_VALIDATED",
        "declaredSolutionCount": len(solutions),
        "domainStatuses": {domain: details["status"] for domain, details in domains.items()},
        "checks": rule_checks,
        "limitations": ["A passing manifest/package check does not imply integration, security scan, approval, publication, or production verification."],
    }


def validate_package_acceptance(package_root, repository_root, verification="manifest", archive_path=None,
                                checksum_path=None, sbom_path=None, *, clean_install=False, scan=False, product_id=None):
    package_root = Path(package_root).resolve()
    repository_root = Path(repository_root).resolve()
    manifest_path = package_root / "PRODUCT.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8")) if manifest_path.is_file() else {}
    if not manifest and verification == "package-validated":
        raise ValidationError("package verification requires a product PRODUCT.json manifest")
    if manifest.get("solutions"):
        report = validate_solution_product(package_root, repository_root, verification, archive_path, checksum_path, sbom_path, clean_install=clean_install)
        checks = [item for item in report["checks"] if item.get("rule") != "malware-scan"]
        digest = _verify_archive(archive_path, checksum_path) if verification == "package-validated" else None
    else:
        checks = []
        product_id = product_id or manifest.get("slug") or package_root.name
        product_version = manifest.get("version")
        checks.extend([
            {"rule": "product-manifest", "status": "PASS" if manifest else "NOT_VERIFIED", "evidence": "PRODUCT.json slug/version" if manifest else "No product manifest; source-root assessment only."},
            {"rule": "package-content", "status": "PASS" if any(package_root.iterdir()) else "FAIL", "evidence": str(package_root)},
        ])
        if verification == "package-validated":
            digest = _verify_archive(archive_path, checksum_path)
            sbom = _verify_sbom(sbom_path, checksum_path, manifest, digest, archive_path)
            checks.extend([
                {"rule": "artifact-checksum", "status": "PASS", "evidence": {"archive": Path(archive_path).name, "sha256": digest}},
                {"rule": "sbom", "status": "PASS", "evidence": sbom},
            ])
        else:
            digest = None
            checks.extend([
                {"rule": "artifact-checksum", "status": "NOT_VERIFIED", "evidence": "Package verification was not requested."},
                {"rule": "sbom", "status": "NOT_VERIFIED", "evidence": "Package verification was not requested."},
            ])
        report = {"reportSchemaVersion": "1.0", "productId": product_id, "productVersion": product_version,
                  "verificationLevel": "PACKAGE_VALIDATED" if clean_install and verification == "package-validated" else "PACKAGE_INCOMPLETE" if verification == "package-validated" else "MANIFEST_VALIDATED",
                  "declaredSolutionCount": 0, "domainStatuses": {}, "checks": checks, "limitations": []}

    report["checks"] = checks
    scanner = scan_artifacts([archive_path, package_root]) if scan and verification == "package-validated" else None
    static_checks, tools = run_checks(package_root, repository_root, manifest, scanner_result=scanner)
    if clean_install:
        static_checks.append({"ruleId": "PACKAGE-CLEAN-INSTALL", "severity": "info", "status": "PASSED",
                              "file": None, "explanation": "Extracted package tests and smoke checks completed in a fresh temporary execution directory; no OS/network sandbox is implied.",
                              "recommendation": None, "verification": "package-builder-evidence", "notApplicableReason": None,
                              "evidence": "products/package_delivery.py"})
    else:
        static_checks.append({"ruleId": "PACKAGE-CLEAN-INSTALL", "severity": "warning",
                              "status": "NOT_VERIFIED",
                              "file": None, "explanation": "Clean virtual-environment installation and execution evidence was not supplied.",
                              "recommendation": "Run the package builder's extracted clean-environment tests and smoke checks.",
                              "verification": "package-builder-required", "notApplicableReason": None, "evidence": None})
    report["checks"].extend(static_checks)
    if verification == "package-validated":
        try:
            archive_evidence = validate_zip(archive_path, manifest["slug"])
            report["checks"].append({"ruleId": "PACKAGE-ARCHIVE-STRUCTURE", "severity": "info", "status": "PASSED",
                                     "file": Path(archive_path).name, "explanation": "ZIP paths, file types, permissions, CRCs and expansion bounds passed.",
                                     "recommendation": None, "verification": "bounded-archive-inspection", "notApplicableReason": None,
                                     "evidence": archive_evidence})
        except ValueError as error:
            report["checks"].append({"ruleId": "PACKAGE-ARCHIVE-STRUCTURE", "severity": "critical", "status": "FAILED",
                                     "file": Path(archive_path).name, "explanation": str(error), "recommendation": "Rebuild from reviewed package source.",
                                     "verification": "bounded-archive-inspection", "notApplicableReason": None, "evidence": None})
    summary = summarize([item for item in report["checks"] if "status" in item])
    report.update({"archiveSha256": digest if verification == "package-validated" else None,
                   "sbomVerification": next((item.get("evidence") for item in report["checks"] if item.get("rule") == "sbom" or item.get("ruleId") == "SEC-MALWARE-SCAN"), None),
                   "checks": report["checks"], "tools": tools,
                   "acceptance": summary, "overallStatus": summary["overallStatus"]})
    # Normalize legacy rule records and new standards records without losing backwards-compatible fields.
    for item in report["checks"]:
        if "ruleId" not in item:
            item["ruleId"] = item["rule"]
            item["status"] = {"PASS": "PASSED", "FAIL": "FAILED", "NOT_RUN": "NOT_VERIFIED"}.get(item["status"], item["status"])
            item.setdefault("severity", "info" if item["status"] == "PASSED" else "warning")
            item.setdefault("file", None)
            item.setdefault("explanation", item.get("rule", "Package acceptance check"))
            item.setdefault("recommendation", None)
            item.setdefault("verification", "local-package-check")
            item.setdefault("notApplicableReason", None)
        elif item.get("status") == "PASS":
            item["status"] = "PASSED"
        elif item.get("status") == "FAIL":
            item["status"] = "FAILED"
        elif item.get("status") == "NOT_RUN":
            item["status"] = "NOT_VERIFIED"
        item["applicabilityStatus"] = "APPLICABLE" if item["status"] in {"PASSED", "FAILED", "WARNING"} else item["status"]
    report["acceptance"] = summarize(report["checks"])
    report["overallStatus"] = report["acceptance"]["overallStatus"]
    report["applicability"] = [{"ruleId": item["ruleId"], "status": item["applicabilityStatus"], "result": item["status"],
                                "reason": item.get("notApplicableReason")}
                               for item in report["checks"]]
    report["passedChecks"] = [item["ruleId"] for item in report["checks"] if item["status"] == "PASSED"]
    report["failedChecks"] = [item["ruleId"] for item in report["checks"] if item["status"] == "FAILED"]
    report["warnings"] = [item["ruleId"] for item in report["checks"] if item["status"] == "WARNING"]
    report["externalChecksNotVerified"] = [item["ruleId"] for item in report["checks"] if item["status"] in {"NOT_VERIFIED", "NOT_SCANNED"}]
    report_schema = json.loads((REPOSITORY_ROOT / "shared/schemas/acceptance-report.v1.schema.json").read_text(encoding="utf-8"))
    _validate_schema(report, report_schema, report_schema, "$acceptanceReport")
    return report


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--package-root", required=True, type=Path)
    parser.add_argument("--repository-root", type=Path, default=REPOSITORY_ROOT)
    parser.add_argument("--verification", choices=["manifest", "package-validated"], default="manifest")
    parser.add_argument("--archive", type=Path)
    parser.add_argument("--checksums", type=Path)
    parser.add_argument("--sbom", type=Path)
    parser.add_argument("--report", type=Path)
    parser.add_argument("--clean-install", action="store_true", help="Record successful package-builder clean-environment evidence")
    parser.add_argument("--scan", action="store_true", help="Run an installed supported malware scanner, if available")
    parser.add_argument("--product-id", help="Display identity for a source-only assessment without PRODUCT.json")
    args = parser.parse_args(argv)
    try:
        report = validate_package_acceptance(args.package_root, args.repository_root, args.verification,
                                             args.archive, args.checksums, args.sbom,
                                             clean_install=args.clean_install, scan=args.scan, product_id=args.product_id)
        encoded = json.dumps(report, indent=2, sort_keys=True) + "\n"
        if args.report:
            args.report.parent.mkdir(parents=True, exist_ok=True)
            args.report.write_text(encoded, encoding="utf-8")
        sys.stdout.write(encoded)
        return 1 if report["overallStatus"] == "REJECTED" else 0
    except (OSError, KeyError, TypeError, json.JSONDecodeError, ValidationError) as error:
        print(f"solution-standards: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
