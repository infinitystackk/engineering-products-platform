"""Reusable static engineering standards checks used by product acceptance."""

import shutil
import subprocess

from .common import result
from .iac import check_iac
from .identity import check_identity
from .observability import check_observability
from .pipelines import check_pipelines
from .security import check_security


def _pipeline_roots(package_root, repository_root, manifest):
    roots = [package_root]
    if not isinstance(manifest, dict):
        return roots
    for solution in manifest.get("solutions", []):
        for pipeline in solution.get("pipelines", {}).values():
            for reference in pipeline.get("files", []):
                for search_root in (package_root, repository_root):
                    candidate = search_root / reference
                    if candidate.is_file() and not candidate.is_symlink():
                        roots.append(candidate)
                        break
    return roots


def run_checks(package_root, repository_root, manifest=None, *, scanner_result=None):
    package_root = package_root.resolve()
    repository_root = repository_root.resolve()
    context = [package_root, repository_root]
    pipeline_roots = _pipeline_roots(package_root, repository_root, manifest)
    solutions = manifest.get("solutions", []) if isinstance(manifest, dict) else []
    require_pipeline = any(any(pipe.get("status") == "implemented" for pipe in solution.get("pipelines", {}).values())
                           for solution in solutions)
    monitoring_required = any(solution.get("monitoring", {}).get("status") == "implemented" for solution in solutions)
    checks = []
    checks.extend(check_identity(pipeline_roots, context))
    checks.extend(check_iac([package_root], context))
    checks.extend(check_pipelines(pipeline_roots, context, require_workflow=require_pipeline))
    checks.extend(check_observability([package_root], context, monitoring_required=monitoring_required))
    checks.extend(check_security([package_root], context, exceptions_path=package_root / ".standards-exceptions.json"))
    checks.append(scanner_result or result("SEC-MALWARE-SCAN", "NOT_SCANNED", "No scan result was provided to the acceptance runner.",
                                           severity="warning", verification="scanner-not-run",
                                           recommendation="Run an approved malware scanner before approval."))
    commands = {"rubyPsychYaml": ("ruby", ["--version"]), "terraform": ("terraform", ["version"]),
                "tflint": ("tflint", ["--version"]), "checkov": ("checkov", ["--version"]),
                "helm": ("helm", ["version", "--short"]), "promtool": ("promtool", ["--version"]),
                "clamscan": ("clamscan", ["--version"]), "clamdscan": ("clamdscan", ["--version"])}
    tools = {}
    for key, (binary, args) in commands.items():
        executable = shutil.which(binary)
        version = None
        if executable:
            try:
                proc = subprocess.run([executable, *args], capture_output=True, text=True, timeout=3, check=False)
                version = (proc.stdout or proc.stderr or "").strip().splitlines()[0][:200] if proc.returncode == 0 else None
            except (OSError, subprocess.TimeoutExpired, IndexError):
                version = None
        tools[key] = {"available": bool(executable), "version": version or ("version-unavailable" if executable else "not-installed")}
    return checks, tools


def summarize(checks):
    counts = {status: sum(1 for item in checks if item["status"] == status)
              for status in ("PASSED", "FAILED", "WARNING", "NOT_APPLICABLE", "NOT_IMPLEMENTED", "NOT_VERIFIED", "NOT_SCANNED", "APPLICABLE")}
    overall = "REJECTED" if counts["FAILED"] else "PARTIAL" if any(counts[key] for key in ("WARNING", "NOT_IMPLEMENTED", "NOT_VERIFIED", "NOT_SCANNED")) else "ACCEPTED"
    return {"overallStatus": overall, "counts": counts}
