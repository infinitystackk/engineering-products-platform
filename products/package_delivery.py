#!/usr/bin/env python3
"""Build deterministic local product ZIPs and verify each extracted package."""
import hashlib
import http.server
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import venv
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from tools.solution_standards.checks.package import validate_requirements_file, validate_zip

OUTPUT = Path(os.environ.get("EPP_DELIVERY_OUTPUT", ROOT / "artifacts" / "delivery-products"))
PRODUCTS = {
    "engineering-ai-data": Path("products/ai-data/engineering-ai-data"),
    "engineering-issue-triage-cli": Path("products/product-factory/issue-triage-cli"),
    "credential-tripwire": Path("products/security/credential-tripwire"),
    "image-baseline-guard": Path("products/devops/image-baseline-guard"),
    "service-readiness-probe": Path("products/observability/service-readiness-probe"),
    "environment-contract-auditor": Path("products/devops/env-contract-auditor"),
    "ado-variable-search": Path("products/devops/ado-variable-search"),
}


def run(command, cwd, expected=0, *, timeout=120, env=None, resource_limited=False):
    options = {}
    if resource_limited and os.name == "posix":
        def apply_limits():
            try:
                import resource
                resource.setrlimit(resource.RLIMIT_CPU, (max(1, timeout - 5), timeout))
                resource.setrlimit(resource.RLIMIT_FSIZE, (100 * 1024 * 1024, 100 * 1024 * 1024))
                resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
            except (ImportError, OSError, ValueError):
                pass
        options["preexec_fn"] = apply_limits
    try:
        result = subprocess.run(command, cwd=cwd, text=True, capture_output=True, check=False, timeout=timeout, env=env, **options)
    except subprocess.TimeoutExpired as error:
        raise RuntimeError(f"command {command!r} exceeded {timeout} second timeout") from error
    if result.returncode != expected:
        raise RuntimeError(f"command {command!r} returned {result.returncode}, expected {expected}\n{result.stdout}\n{result.stderr}")
    return result


def record_checksum(path, *, replace_existing=False):
    checksum_file = OUTPUT / "SHA256SUMS"
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    lines = checksum_file.read_text(encoding="ascii").splitlines() if checksum_file.exists() else []
    found = [line for line in lines if line.split()[-1:] == [path.name]]
    if found and found != [f"{digest}  {path.name}"] and not replace_existing:
        raise RuntimeError(f"refusing to change immutable checksum entry: {path.name}")
    if found and found != [f"{digest}  {path.name}"] and replace_existing:
        lines = [line for line in lines if line.split()[-1:] != [path.name]]
        lines.append(f"{digest}  {path.name}")
        checksum_file.write_text("\n".join(lines) + "\n", encoding="ascii")
    elif not found:
        lines.append(f"{digest}  {path.name}")
        checksum_file.write_text("\n".join(lines) + "\n", encoding="ascii")


def smoke(slug, directory, python=sys.executable, env=None):
    py = python
    if slug == "engineering-ai-data":
        result = run([py, "src/aiops_signal_analyzer.py", "examples/metrics.csv"], directory, env=env, resource_limited=True)
        report = json.loads(result.stdout)
        assert report["input"]["observationCount"] == 8
        assert report["anomalyCount"] == 2
        assert report["incidentCount"] == 1
        assert report["incidents"][0]["remediation"]["status"] == "not-executed"
    elif slug == "engineering-issue-triage-cli":
        result = run([py, "src/issue_triage.py", "--input", "examples/demo-issues.csv", "--as-of", "2026-11-25T00:00:00Z"], directory, env=env, resource_limited=True)
        assert '"input_rows": 2' in result.stdout
    elif slug == "credential-tripwire":
        run([py, "src/credential_tripwire.py", "examples"], directory, env=env, resource_limited=True)
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            key = "api" + "_key"
            fake_value = "sample-fake-" + "token-value-123456"
            (root / "config.txt").write_text(f"{key}={fake_value}\n", encoding="utf-8")
            result = run([py, str(directory / "src/credential_tripwire.py"), str(root)], directory, expected=1, env=env, resource_limited=True)
            assert "REDACTED" in result.stdout and "sample-fake-token-value" not in result.stdout
    elif slug == "image-baseline-guard":
        run([py, "src/image_baseline_guard.py", "examples/Dockerfile"], directory, env=env, resource_limited=True)
        with tempfile.TemporaryDirectory() as tmp:
            file = Path(tmp) / "Dockerfile"
            file.write_text("FROM node:latest\n", encoding="utf-8")
            run([py, str(directory / "src/image_baseline_guard.py"), str(file)], directory, expected=1, env=env, resource_limited=True)
    elif slug == "service-readiness-probe":
        class Handler(http.server.BaseHTTPRequestHandler):
            def do_GET(self):
                self.send_response(204)
                self.end_headers()
            def log_message(self, *_args):
                pass
        server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        worker = threading.Thread(target=server.serve_forever, daemon=True)
        worker.start()
        try:
            url = f"http://127.0.0.1:{server.server_port}/health"
            result = run([py, "src/service_readiness_probe.py", url, "--attempts", "1"], directory, env=env, resource_limited=True)
            assert '"healthy": true' in result.stdout
        finally:
            server.shutdown()
            worker.join(timeout=2)
            server.server_close()
    elif slug == "environment-contract-auditor":
        result = run([py, "src/env_contract_auditor.py", "examples/development.env.example", "examples/required-keys.txt"], directory, env=env, resource_limited=True)
        assert '"ok": true' in result.stdout
    elif slug == "ado-variable-search":
        executable = shutil.which("pwsh")
        if executable:
            run([executable, "-NoLogo", "-NoProfile", "./Search-AdoPipelineVariables.ps1", "-Operation", "validate",
                 "-Organization", "contoso", "-SearchTerm", "ADO_PACKAGE_SMOKE"], directory, timeout=30)


def run_package_tests(slug, extracted, python, env):
    if slug == "ado-variable-search":
        executable = shutil.which("pwsh")
        if not executable:
            print(f"NOT_VERIFIED {slug}: pwsh is not installed; PowerShell tests were not run")
            return False
        command = [executable, "-NoLogo", "-NoProfile", "-Command",
                   "if (-not (Get-Module -ListAvailable Pester | Where-Object Version -ge ([version]'5.5.0'))) { throw 'Pester 5.5+ is required' }; Invoke-Pester -Path ./tests -CI"]
        run(command, extracted, timeout=180, resource_limited=True)
        return True
    run([python, "-m", "unittest", "discover", "-s", "tests", "-v"], extracted,
        timeout=120, env=env, resource_limited=True)
    return True


def archive(slug, source):
    metadata = json.loads((source / "PRODUCT.json").read_text(encoding="utf-8"))
    version = metadata.get("version", "")
    if not isinstance(version, str) or not re.fullmatch(r"\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?", version):
        raise RuntimeError(f"{slug}: invalid semantic version {version!r}")
    destination = OUTPUT / f"{slug}-{version}.zip"
    if destination.is_symlink():
        raise RuntimeError(f"refusing to overwrite symbolic link: {destination}")
    with tempfile.NamedTemporaryFile(prefix=f".{slug}-", suffix=".zip", dir=OUTPUT, delete=False) as temp_file:
        temporary = Path(temp_file.name)
    try:
        with zipfile.ZipFile(temporary, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as bundle:
            for file in sorted(source.rglob("*")):
                if not file.is_file() or file.is_symlink() or "__pycache__" in file.parts or file.suffix == ".pyc":
                    continue
                relative = file.relative_to(source).as_posix()
                info = zipfile.ZipInfo(f"{slug}/{relative}", date_time=(2020, 1, 1, 0, 0, 0))
                info.compress_type = zipfile.ZIP_DEFLATED
                info.external_attr = 0o100644 << 16
                bundle.writestr(info, file.read_bytes())
        if destination.exists():
            if hashlib.sha256(destination.read_bytes()).digest() != hashlib.sha256(temporary.read_bytes()).digest():
                raise RuntimeError(f"refusing to overwrite immutable package version: {destination.name}; increment the product version")
        else:
            temporary.replace(destination)
    finally:
        temporary.unlink(missing_ok=True)
    return destination


def verify(slug, package):
    with tempfile.TemporaryDirectory(prefix="epp-product-") as tmp:
        with zipfile.ZipFile(package) as bundle:
            validate_zip(package, slug)
            bundle.extractall(tmp)
        extracted = Path(tmp) / slug
        venv_path = Path(tmp) / ".venv"
        venv.EnvBuilder(with_pip=True, clear=True).create(venv_path)
        python = venv_path / ("Scripts/python.exe" if os.name == "nt" else "bin/python")
        env = {"PATH": os.pathsep.join([str(python.parent), "/usr/bin", "/bin"]),
               "PYTHONNOUSERSITE": "1", "PYTHONDONTWRITEBYTECODE": "1", "LANG": "C.UTF-8",
               "TMPDIR": tmp, "TEMP": tmp, "TMP": tmp}
        requirements = extracted / "requirements.txt"
        if requirements.is_file():
            requirement_errors = validate_requirements_file(requirements)
            if requirement_errors:
                raise RuntimeError(f"{slug}: unsafe/unpinned offline requirements: {'; '.join(requirement_errors)}")
            # Dependency resolution is deliberately offline: acceptance must not download or execute an unreviewed package.
            run([str(python), "-m", "pip", "--disable-pip-version-check", "install", "--no-index", "--only-binary=:all:", "--requirement", str(requirements)],
                extracted, timeout=120, env=env, resource_limited=True)
        package_tests_passed = run_package_tests(slug, extracted, str(python), env)
        smoke(slug, extracted, str(python), env)
        manifest = json.loads((extracted / "PRODUCT.json").read_text(encoding="utf-8"))
        if manifest.get("slug") != slug or manifest.get("version") != package.stem.removeprefix(f"{slug}-") or manifest.get("license") != "MIT" or manifest.get("status") not in {"tested-candidate-unpublished", "implementation-candidate-unpublished"}:
            raise RuntimeError(f"{slug}: product metadata failed validation")
        if manifest.get("recommended_price", {}).get("active") is not False:
            raise RuntimeError(f"{slug}: advisory pricing must remain inactive until listing approval")
        if not (extracted / manifest.get("entrypoint", "")).is_file() or not (extracted / manifest.get("preview", "")).is_file():
            raise RuntimeError(f"{slug}: entrypoint or preview asset is missing")
        required = ["README.md", "INSTALLATION.md", "USAGE.md", "CONFIGURATION.md", "TROUBLESHOOTING.md", "SECURITY.md", "CHANGELOG.md", "VERSION", "PRODUCT.json", "preview.svg", "LICENSE", "tests"]
        missing = [name for name in required if not (extracted / name).exists()]
        if missing:
            raise RuntimeError(f"{slug}: missing delivery files {missing}")
        sbom = OUTPUT / "sbom" / f"{slug}-{manifest['version']}.spdx.json"
        run([sys.executable, str(ROOT / "tools/solution_standards/generate_sbom.py"),
             "--archive", str(package), "--output", str(sbom), "--slug", slug, "--version", manifest["version"]], extracted)
        record_checksum(sbom)
        if manifest.get("solutions"):
            report = OUTPUT / "acceptance" / f"{slug}-{manifest['version']}.json"
        else:
            report = OUTPUT / "acceptance" / f"{slug}-{manifest['version']}.json"
        command = [sys.executable, str(ROOT / "tools/solution_standards/validate.py"),
                   "--package-root", str(extracted), "--repository-root", str(ROOT),
                   "--verification", "package-validated", "--archive", str(package),
                   "--checksums", str(OUTPUT / "SHA256SUMS"), "--sbom", str(sbom),
                   "--report", str(report), "--scan"]
        if package_tests_passed:
            command.append("--clean-install")
        try:
            run(command, extracted, timeout=180)
        except RuntimeError:
            if report.is_file():
                acceptance = json.loads(report.read_text(encoding="utf-8"))
                if any(item.get("ruleId") == "SEC-MALWARE-SCAN" and item.get("status") == "FAILED"
                       for item in acceptance.get("checks", [])):
                    from tools.solution_standards.checks.malware import quarantine_artifact
                    quarantined = quarantine_artifact(package, OUTPUT / "quarantine")
                    raise RuntimeError(f"{slug}: malware scanner reported a detection; artifact copied to quarantine {quarantined}")
            raise
        record_checksum(report, replace_existing=True)
        acceptance = json.loads(report.read_text(encoding="utf-8"))
        malware_scan = next((item for item in acceptance.get("checks", [])
                             if item.get("ruleId") == "SEC-MALWARE-SCAN"), None)
        if malware_scan is None or malware_scan.get("status") != "PASSED":
            raise RuntimeError(f"{slug}: current clean ClamAV evidence is required for delivery acceptance; got {malware_scan and malware_scan.get('status')}")
        # Run the repository's own redacting scanner over the extracted deliverable.
        scanner_archive = OUTPUT / "credential-tripwire-1.0.0.zip"
        if scanner_archive.exists():
            with tempfile.TemporaryDirectory(prefix="epp-product-scan-") as scan_tmp:
                with zipfile.ZipFile(scanner_archive) as scanner_bundle:
                    scanner_bundle.extractall(scan_tmp)
                scanner = Path(scan_tmp) / "credential-tripwire" / "src" / "credential_tripwire.py"
                report = run([sys.executable, str(scanner), str(extracted), "--json"], extracted)
                scan = json.loads(report.stdout)
                if scan["finding_count"] or scan["skipped_count"]:
                    raise RuntimeError(f"{slug}: secret scan found issues or skipped files: {scan}")
        return package_tests_passed


def main():
    import argparse
    parser = argparse.ArgumentParser(description="Build and verify private downloadable product packages.")
    parser.add_argument("--product", choices=sorted(PRODUCTS), action="append",
                        help="Build only the selected product (repeat to select multiple).")
    args = parser.parse_args()
    OUTPUT.mkdir(parents=True, exist_ok=True)
    selected = args.product or list(PRODUCTS)
    packages = {slug: archive(slug, ROOT / PRODUCTS[slug]) for slug in selected}
    for package in packages.values():
        record_checksum(package)
    test_results = {}
    for slug, package in packages.items():
        test_results[slug] = verify(slug, package)
        digest = hashlib.sha256(package.read_bytes()).hexdigest()
        status = "extracted-tests-passed" if test_results[slug] else "package-tests-not-verified"
        print(f"{status} {slug} {package.stat().st_size} bytes sha256={digest}")
    passed = sum(1 for value in test_results.values() if value)
    not_verified = len(test_results) - passed
    print(f"processed {len(test_results)} package(s): executable tests passed={passed}, not_verified={not_verified}")


if __name__ == "__main__":
    main()
