import json
import subprocess
import tempfile
import unittest
import zipfile
from datetime import datetime, timezone
from pathlib import Path
from unittest.mock import patch

from tools.solution_standards.checks.iac import check_iac
from tools.solution_standards.checks.identity import check_identity
from tools.solution_standards.checks.malware import available_scanner, quarantine_artifact, scan_artifact, scan_artifacts
from tools.solution_standards.checks.observability import check_observability
from tools.solution_standards.checks.package import ArchiveValidationError, validate_requirements_file, validate_zip
from tools.solution_standards.checks.pipelines import check_pipelines
from tools.solution_standards.checks.security import check_security

REPO_ROOT = Path(__file__).resolve().parents[3]


class CheckTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)

    def tearDown(self):
        self.temp.cleanup()

    def write(self, relative, content):
        path = self.root / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding="utf-8")
        return path

    @staticmethod
    def statuses(checks):
        return {check["ruleId"]: check["status"] for check in checks}

    @staticmethod
    def clam_runner(scan_return_code=0, scan_output="OK"):
        def run(command, **_kwargs):
            if "--version" in command:
                now = datetime.now(timezone.utc).strftime("%a %b %d %H:%M:%S %Y")
                return subprocess.CompletedProcess(command, 0, f"ClamAV 1.5.5/28000/{now}", "")
            return subprocess.CompletedProcess(command, scan_return_code, scan_output, "")
        return run

    def test_valid_oidc_is_static_only_and_external_auth_not_verified(self):
        self.write(".github/workflows/deploy.yml", """name: deploy
on: workflow_dispatch
permissions:
  id-token: write
  contents: read
jobs:
  deploy:
    steps:
      - uses: aws-actions/configure-aws-credentials@0123456789abcdef0123456789abcdef01234567
        with:
          role-to-assume: arn:aws:iam::123456789012:role/deploy
          aws-region: us-east-1
""")
        checks = check_identity([self.root])
        self.assertIn("PASSED", self.statuses(checks).values())
        self.assertEqual("NOT_VERIFIED", self.statuses(checks)["IAM-EXTERNAL-FEDERATION"])

    def test_invalid_oidc_broad_permissions_and_plaintext_secret(self):
        self.write(".github/workflows/deploy.yml", """permissions: write-all
steps:
  - run: deploy
env:
  CLIENT_SECRET: 'real-secret-value-that-is-long'
""")
        statuses = self.statuses(check_identity([self.root]))
        self.assertEqual("FAILED", statuses["IAM-LEAST-PRIVILEGE"])
        self.assertEqual("FAILED", statuses["SEC-PLAINTEXT-CREDENTIAL"])

    def test_wildcard_cloud_policy_is_rejected(self):
        self.write("iam/trust-policy.json", '{"Action":"*","Resource":"*","Principal":{"AWS":"*"}}')
        statuses = self.statuses(check_identity([self.root]))
        self.assertEqual("FAILED", statuses["IAM-WILDCARD-ADMIN"])
        self.assertEqual("FAILED", statuses["IAM-WILDCARD-TRUST"])

    def test_identity_not_applicable_has_reason(self):
        check = check_identity([self.root])[0]
        self.assertEqual("NOT_APPLICABLE", check["status"])
        self.assertTrue(check["notApplicableReason"])

    def test_valid_terraform_remote_state_and_tool_unavailable_are_distinct(self):
        self.write("infrastructure/terraform/root/main.tf", '''terraform {
  required_version = ">= 1.10, < 2.0"
  required_providers { aws = { source = "hashicorp/aws", version = "~> 5.0" } }
  backend "s3" { bucket = "org-state" key = "prod/network.tfstate" region = "us-east-1" encrypt = true use_lockfile = true }
}
resource "aws_vpc" "main" { cidr_block = "10.0.0.0/16" }
''')
        checks = check_iac([self.root])
        statuses = self.statuses(checks)
        self.assertEqual("PASSED", statuses["IAC-REMOTE-STATE"])
        self.assertEqual("NOT_VERIFIED", statuses["IAC-TERRAFORM-VALIDATION"])

    def test_missing_locking_and_public_iac_are_reported(self):
        self.write("terraform/main.tf", '''terraform { required_version = ">= 1.5" required_providers { aws = { source = "hashicorp/aws", version = "~> 5.0" } } backend "s3" { bucket = "x" encrypt = true } }
resource "aws_security_group_rule" "open" { cidr_blocks = ["0.0.0.0/0"] }
''')
        checks = check_iac([self.root])
        self.assertEqual("WARNING", self.statuses(checks)["IAC-REMOTE-STATE"])
        self.assertEqual("WARNING", self.statuses(checks)["IAC-PUBLIC-EXPOSURE"])

    def test_reusable_module_state_is_not_applicable_with_reason(self):
        self.write("infrastructure/terraform/module/main.tf", 'resource "aws_vpc" "x" { cidr_block = "10.0.0.0/16" }')
        state = next(check for check in check_iac([self.root]) if check["ruleId"] == "IAC-REMOTE-STATE")
        self.assertEqual("NOT_APPLICABLE", state["status"])
        self.assertTrue(state["notApplicableReason"])

    def test_valid_github_actions_and_yaml_parse(self):
        self.write(".github/workflows/test.yml", """name: tests
on: [push, pull_request]
permissions:
  contents: read
jobs:
  test:
    steps:
      - uses: actions/checkout@0123456789abcdef0123456789abcdef01234567
      - run: python -m unittest
""")
        checks = check_pipelines([self.root], require_workflow=True)
        statuses = self.statuses(checks)
        self.assertEqual("PASSED", statuses["CICD-YAML-SYNTAX"])
        self.assertEqual("PASSED", statuses["CICD-ACTION-PINNING"])
        self.assertEqual("PASSED", statuses["CICD-EXECUTABLE-COMMANDS"])

    def test_invalid_github_actions_permissions_fail(self):
        self.write(".github/workflows/test.yml", "permissions: write-all\njobs:\n  t:\n    steps:\n      - run: python -m unittest\n")
        self.assertEqual("FAILED", self.statuses(check_pipelines([self.root]))["CICD-MINIMUM-PERMISSIONS"])

    def test_valid_azure_devops_pipeline_has_real_script(self):
        self.write("azure-pipelines.yml", """trigger: none
pool:
  vmImage: ubuntu-latest
steps:
  - script: python -m unittest discover -s tests
    displayName: Run tests
""")
        statuses = self.statuses(check_pipelines([self.root], require_workflow=True))
        self.assertEqual("PASSED", statuses["CICD-YAML-SYNTAX"])
        self.assertEqual("PASSED", statuses["CICD-EXECUTABLE-COMMANDS"])
        self.assertEqual("NOT_VERIFIED", statuses["CICD-REMOTE-EXECUTION"])

    def test_placeholder_azure_step_is_rejected(self):
        self.write("azure-pipelines.yml", "steps:\n  - script: echo 'pipeline passed'\n")
        self.assertEqual("FAILED", self.statuses(check_pipelines([self.root]))["CICD-EXECUTABLE-COMMANDS"])

    def test_repository_deployment_pipeline_fails_closed_until_real_target_exists(self):
        checks = check_pipelines([REPO_ROOT], context_roots=[REPO_ROOT])
        command_check = next(check for check in checks
            if check["ruleId"] == "CICD-EXECUTABLE-COMMANDS" and check["file"] == "azure-pipelines.yml")
        self.assertEqual("PASSED", command_check["status"])
        pipeline = (REPO_ROOT / "azure-pipelines.yml").read_text(encoding="utf-8")
        self.assertIn('Write-Error "Deployment blocked: no approved provider, deployment target, or deploy task is configured."', pipeline)
        self.assertNotIn("Validation passed. Configure the approved OIDC deployment task", pipeline)

    def test_invalid_yaml_is_not_accepted_as_pipeline(self):
        self.write(".github/workflows/broken.yml", "jobs:\n  build: [unterminated\n")
        self.assertEqual("FAILED", self.statuses(check_pipelines([self.root]))["CICD-YAML-SYNTAX"])

    def test_monitoring_invalid_json_and_metric_mismatch(self):
        self.write("monitoring/grafana-dashboard.json", '{"panels": [}')
        bad = self.statuses(check_observability([self.root], monitoring_required=True))
        self.assertEqual("FAILED", bad["OBS-JSON-VALID"])
        self.write("monitoring/grafana-dashboard.json", json.dumps({"panels": [{"targets": [{"expr": "http_requests_total"}]}]}))
        mismatch = self.statuses(check_observability([self.root], implemented_metrics={"process_cpu_seconds_total"}))
        self.assertEqual("FAILED", mismatch["OBS-DASHBOARD-METRIC-CONSISTENCY"])

    def test_monitoring_without_asset_is_not_implemented(self):
        check = check_observability([self.root], monitoring_required=True)[0]
        self.assertEqual("NOT_IMPLEMENTED", check["status"])

    def test_secret_scan_and_justified_exception(self):
        secret_file = self.write("src/config.py", 'password = "literal-super-secret-value"\n')
        failed = self.statuses(check_security([self.root]))
        self.assertEqual("FAILED", failed["SEC-PLAINTEXT-CREDENTIAL"])
        exceptions = self.root / ".standards-exceptions.json"
        exceptions.write_text(json.dumps({"SEC-PLAINTEXT-CREDENTIAL": {"justification": "Fixture-only credential pattern in a static analyzer test."}}))
        warned = check_security([self.root], exceptions_path=exceptions)
        item = next(check for check in warned if check["ruleId"] == "SEC-PLAINTEXT-CREDENTIAL")
        self.assertEqual("WARNING", item["status"])
        self.assertEqual("documented-exception", item["verification"])

    def test_archive_extracts_only_safe_in_root_files(self):
        archive = self.root / "safe.zip"
        with zipfile.ZipFile(archive, "w") as bundle:
            bundle.writestr("product/README.md", "safe")
        evidence = validate_zip(archive, "product")
        self.assertEqual(1, evidence["memberCount"])

    def test_archive_path_traversal_is_rejected(self):
        archive = self.root / "bad.zip"
        with zipfile.ZipFile(archive, "w") as bundle:
            bundle.writestr("product/../../escape", "bad")
        with self.assertRaises(ArchiveValidationError):
            validate_zip(archive, "product")

    def test_clean_install_requirements_must_be_exactly_pinned_and_offline(self):
        requirements = self.write("requirements.txt", "requests==2.32.4\n")
        self.assertEqual([], validate_requirements_file(requirements))
        requirements.write_text("git+https://example.invalid/pkg.git\n", encoding="utf-8")
        self.assertTrue(validate_requirements_file(requirements))
        requirements.write_text("requests>=2.0\n", encoding="utf-8")
        self.assertTrue(validate_requirements_file(requirements))

    def test_scanner_unavailable_reports_not_scanned(self):
        target = self.write("target.zip", "opaque")
        with patch("tools.solution_standards.checks.malware.available_scanner", return_value=None):
            check = scan_artifact(target)
        self.assertEqual("NOT_SCANNED", check["status"])

    def test_scanner_detection_and_timeout_are_not_clean(self):
        target = self.write("target.zip", "opaque")
        detected = scan_artifact(target, scanner={"name": "clamscan", "path": "/scanner"},
                                 runner=self.clam_runner(1, "FOUND"))
        self.assertEqual("FAILED", detected["status"])
        def timeout(*_args, **_kwargs):
            raise subprocess.TimeoutExpired("scanner", 120)
        timed = scan_artifact(target, scanner={"name": "clamscan", "path": "/scanner"}, runner=timeout)
        self.assertEqual("NOT_VERIFIED", timed["status"])

    def test_scanner_clean_result_is_pass_only_with_exit_zero(self):
        target = self.write("target.zip", "clean fixture")
        clean = scan_artifact(target, scanner={"name": "clamscan", "path": "/scanner"},
                              runner=self.clam_runner())
        self.assertEqual("PASSED", clean["status"])

    def test_scanner_accepts_space_padded_single_digit_signature_day(self):
        target = self.write("target.zip", "clean fixture")

        def runner(command, **_kwargs):
            if "--version" in command:
                return subprocess.CompletedProcess(command, 0, "ClamAV 1.5.5/28202/Sat Dec  5 11:54:21 2026", "")
            return subprocess.CompletedProcess(command, 0, "OK", "")

        result = scan_artifact(target, scanner={"name": "clamscan", "path": "/scanner"}, runner=runner,
                               now=datetime(2026, 12, 6, tzinfo=timezone.utc))
        self.assertEqual("PASSED", result["status"])

    def test_scanner_checks_both_archive_and_extracted_tree(self):
        archive = self.write("package.zip", "zip")
        extracted = self.root / "extracted"
        extracted.mkdir()
        (extracted / "file.py").write_text("print('safe')")
        calls = []
        def clean_runner(command, **_kwargs):
            calls.append(command)
            if "--version" in command:
                now = datetime.now(timezone.utc).strftime("%a %b %d %H:%M:%S %Y")
                return subprocess.CompletedProcess(command, 0, f"ClamAV 1.5.5/28000/{now}", "")
            return subprocess.CompletedProcess(command, 0, "OK", "")
        report = scan_artifacts([archive, extracted], scanner={"name": "clamscan", "path": "/scanner"}, runner=clean_runner)
        self.assertEqual("PASSED", report["status"])
        self.assertEqual(4, len(calls))  # each target requires a dated version check and a scan

    def test_stale_signatures_and_changed_target_cannot_pass(self):
        target = self.write("target.zip", "fixture")
        stale = lambda command, **_kwargs: subprocess.CompletedProcess(
            command, 0, "ClamAV 1.5.5/1/Mon Jan 01 00:00:00 2020", "")
        self.assertEqual("NOT_VERIFIED", scan_artifact(target, scanner={"name": "clamscan", "path": "/scanner"},
            runner=stale)["status"])

        def mutating_runner(command, **_kwargs):
            if "--version" in command:
                now = datetime.now(timezone.utc).strftime("%a %b %d %H:%M:%S %Y")
                return subprocess.CompletedProcess(command, 0, f"ClamAV 1.5.5/28000/{now}", "")
            target.write_text("changed during scan", encoding="utf-8")
            return subprocess.CompletedProcess(command, 0, "OK", "")
        check = scan_artifact(target, scanner={"name": "clamscan", "path": "/scanner"}, runner=mutating_runner)
        self.assertEqual("NOT_VERIFIED", check["status"])
        self.assertEqual("target-changed-during-scan", check["verification"])

    @unittest.skipUnless(available_scanner(), "ClamAV not installed")
    def test_real_clamav_detects_harmless_eicar_fixture_when_signatures_are_current(self):
        scanner = available_scanner()
        version = subprocess.run([scanner["path"], *([f"--database={scanner['database']}"] if scanner.get("database") else []),
                                  "--version"], capture_output=True, text=True, check=False)
        from tools.solution_standards.checks.malware import _signature_date
        if not _signature_date(version.stdout.strip()):
            self.skipTest("ClamAV signature database is not configured")
        eicar = "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*"
        fixture = self.write("eicar-test-only.txt", eicar)
        check = scan_artifact(fixture, scanner=scanner)
        self.assertEqual("FAILED", check["status"], check)
        self.assertEqual("clamav-detection", check["verification"])

    def test_infected_artifact_copy_is_collision_safe_quarantine(self):
        source = self.write("package.zip", "infected fixture")
        quarantined = quarantine_artifact(source, self.root / "quarantine")
        self.assertTrue(quarantined.is_file())
        self.assertEqual(source.read_bytes(), quarantined.read_bytes())


if __name__ == "__main__":
    unittest.main()
