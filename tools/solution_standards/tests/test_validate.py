import hashlib
import importlib.util
import contextlib
import io
import json
import shutil
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SPEC = importlib.util.spec_from_file_location("solution_standards_validate", ROOT / "tools/solution_standards/validate.py")
tool = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(tool)
SOURCE = ROOT / "products/ai-data/engineering-ai-data"
SBOM_SPEC = importlib.util.spec_from_file_location("solution_standards_sbom", ROOT / "tools/solution_standards/generate_sbom.py")
sbom_tool = importlib.util.module_from_spec(SBOM_SPEC)
SBOM_SPEC.loader.exec_module(sbom_tool)
CONFIG_SPEC = importlib.util.spec_from_file_location("solution_standards_config", ROOT / "tools/solution_standards/validate_config.py")
config_tool = importlib.util.module_from_spec(CONFIG_SPEC)
CONFIG_SPEC.loader.exec_module(config_tool)


class SolutionStandardsTests(unittest.TestCase):
    def copied_manifest(self, directory):
        package_root = Path(directory)
        shutil.copytree(SOURCE, package_root, dirs_exist_ok=True)
        manifest = json.loads((SOURCE / "PRODUCT.json").read_text(encoding="utf-8"))
        (package_root / "PRODUCT.json").write_text(json.dumps(manifest), encoding="utf-8")
        return package_root, manifest

    def test_devops_domain_uses_the_existing_solution_schema(self):
        with tempfile.TemporaryDirectory() as tmp:
            product = Path(tmp) / "ado-variable-search"
            shutil.copytree(ROOT / "products/devops/ado-variable-search", product)
            manifest_path = product / "PRODUCT.json"
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            # The test validates schema compatibility, not the current package lifecycle evidence.
            manifest["solutions"][0]["status"] = "LOCALLY_TESTED"
            manifest["domains"]["devops"]["status"] = "LOCALLY_TESTED"
            manifest_path.write_text(json.dumps(manifest), encoding="utf-8")
            report = tool.validate_solution_product(product, ROOT)
        self.assertEqual("ado-variable-search", report["productId"])
        self.assertEqual({"devops": "LOCALLY_TESTED"}, report["domainStatuses"])

    def test_manifest_backed_about_content_is_supported_and_required_to_be_substantive(self):
        with tempfile.TemporaryDirectory() as tmp:
            product = Path(tmp) / "ado-variable-search"
            shutil.copytree(ROOT / "products/devops/ado-variable-search", product)
            manifest_path = product / "PRODUCT.json"
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            self.assertGreaterEqual(len(manifest["solutions"][0]["about"]), 30)
            # Exercise the About metadata contract independently of package verification status.
            manifest["solutions"][0]["status"] = "LOCALLY_TESTED"
            manifest["domains"]["devops"]["status"] = "LOCALLY_TESTED"
            manifest_path.write_text(json.dumps(manifest), encoding="utf-8")
            self.assertEqual("MANIFEST_VALIDATED", tool.validate_solution_product(product, ROOT)["verificationLevel"])

    def test_shared_configuration_schema_validator_accepts_example_and_rejects_extra_fields(self):
        schema = ROOT / "products/devops/ado-variable-search/config/ado-variable-search.schema.json"
        example = ROOT / "products/devops/ado-variable-search/config/ado-variable-search.example.json"
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(0, config_tool.main(["--schema", str(schema), "--configuration", str(example)]))
        with tempfile.TemporaryDirectory() as tmp:
            invalid = Path(tmp) / "invalid.json"
            data = json.loads(example.read_text(encoding="utf-8"))
            data["secretValue"] = "not-allowed"
            invalid.write_text(json.dumps(data), encoding="utf-8")
            with contextlib.redirect_stderr(io.StringIO()):
                self.assertEqual(1, config_tool.main(["--schema", str(schema), "--configuration", str(invalid)]))

    def test_rejects_stale_package_validated_status_without_current_package_evidence(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, manifest = self.copied_manifest(tmp)
            manifest["solutions"][0]["status"] = "PACKAGE_VALIDATED"
            manifest["domains"]["aiops"]["status"] = "PACKAGE_VALIDATED"
            (package_root / "PRODUCT.json").write_text(json.dumps(manifest), encoding="utf-8")
            with self.assertRaisesRegex(tool.ValidationError, "without this run's extracted-package evidence"):
                tool.validate_solution_product(package_root, ROOT)

    def test_validates_manifest_and_exact_archive_checksum(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, _ = self.copied_manifest(tmp)
            archive = Path(tmp) / "engineering-ai-data-1.0.2.zip"
            archive.write_bytes(b"package bytes")
            digest = hashlib.sha256(archive.read_bytes()).hexdigest()
            sbom = Path(tmp) / "engineering-ai-data-1.0.2.spdx.json"
            # Build a real SPDX inventory bound to this test archive.
            with __import__("zipfile").ZipFile(archive, "w") as bundle:
                bundle.writestr("engineering-ai-data/PRODUCT.json", json.dumps({"slug": "engineering-ai-data", "version": "1.0.2"}))
                bundle.writestr("engineering-ai-data/README.md", "test")
            digest = hashlib.sha256(archive.read_bytes()).hexdigest()
            sbom_tool.generate_sbom(archive, sbom, "engineering-ai-data", "1.0.2")
            sbom_digest = hashlib.sha256(sbom.read_bytes()).hexdigest()
            sums = Path(tmp) / "SHA256SUMS"
            sums.write_text(f"{digest}  {archive.name}\n{sbom_digest}  {sbom.name}\n", encoding="ascii")
            report = tool.validate_solution_product(package_root, ROOT, "package-validated", archive, sums, sbom, clean_install=True)
        self.assertEqual("PACKAGE_VALIDATED", report["verificationLevel"])
        self.assertIn("PASS", [item["status"] for item in report["checks"]])
        self.assertIn("NOT_SCANNED", [item["status"] for item in report["checks"]])

    def test_rejects_unexpected_manifest_properties(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, manifest = self.copied_manifest(tmp)
            manifest["solutions"][0]["guessedIntegration"] = True
            (package_root / "PRODUCT.json").write_text(json.dumps(manifest), encoding="utf-8")
            with self.assertRaisesRegex(tool.ValidationError, "unknown properties"):
                tool.validate_solution_product(package_root, ROOT, "package-validated", Path(tmp) / "fake.zip", Path(tmp) / "sums")

    def test_acceptance_report_matches_v1_report_contract_and_preserves_unverified_gates(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, manifest = self.copied_manifest(tmp)
            manifest["solutions"][0]["status"] = "IN_DEVELOPMENT"
            manifest["domains"]["aiops"]["status"] = "IN_DEVELOPMENT"
            (package_root / "PRODUCT.json").write_text(json.dumps(manifest), encoding="utf-8")
            report = tool.validate_package_acceptance(package_root, ROOT)
        self.assertEqual("1.0", report["reportSchemaVersion"])
        self.assertEqual("PARTIAL", report["overallStatus"])
        self.assertIn("NOT_SCANNED", [item["status"] for item in report["checks"]])
        self.assertTrue(all("applicabilityStatus" in item for item in report["checks"]))

    def test_acceptance_report_rejects_failed_mandatory_pipeline_check(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, manifest = self.copied_manifest(tmp)
            manifest["solutions"][0]["status"] = "IN_DEVELOPMENT"
            manifest["domains"]["aiops"]["status"] = "IN_DEVELOPMENT"
            workflow = package_root / ".github/workflows/unsafe.yml"
            workflow.parent.mkdir(parents=True)
            workflow.write_text("permissions: write-all\njobs:\n  test:\n    steps:\n      - run: python -m unittest\n", encoding="utf-8")
            manifest["solutions"][0]["pipelines"]["githubActions"]["files"] = [".github/workflows/unsafe.yml"]
            (package_root / "PRODUCT.json").write_text(json.dumps(manifest), encoding="utf-8")
            report = tool.validate_package_acceptance(package_root, ROOT)
        self.assertEqual("REJECTED", report["overallStatus"])
        self.assertIn("CICD-MINIMUM-PERMISSIONS", report["failedChecks"])

    def test_rejects_sbom_inventory_that_does_not_match_archive_contents(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, _ = self.copied_manifest(tmp)
            archive = Path(tmp) / "engineering-ai-data-1.0.2.zip"
            with __import__("zipfile").ZipFile(archive, "w") as bundle:
                bundle.writestr("engineering-ai-data/PRODUCT.json", json.dumps({"slug": "engineering-ai-data", "version": "1.0.2"}))
                bundle.writestr("engineering-ai-data/README.md", "original")
            sbom = Path(tmp) / "engineering-ai-data-1.0.2.spdx.json"
            sbom_tool.generate_sbom(archive, sbom, "engineering-ai-data", "1.0.2")
            document = json.loads(sbom.read_text(encoding="utf-8"))
            readme = next(item for item in document["files"] if item["fileName"].endswith("README.md"))
            readme["checksums"][0]["checksumValue"] = "0" * 64
            sbom.write_text(json.dumps(document), encoding="utf-8")
            archive_hash = hashlib.sha256(archive.read_bytes()).hexdigest()
            sbom_hash = hashlib.sha256(sbom.read_bytes()).hexdigest()
            sums = Path(tmp) / "SHA256SUMS"
            sums.write_text(f"{archive_hash}  {archive.name}\n{sbom_hash}  {sbom.name}\n", encoding="ascii")
            with self.assertRaisesRegex(tool.ValidationError, "does not exactly match packaged archive"):
                tool.validate_solution_product(package_root, ROOT, "package-validated", archive, sums, sbom, clean_install=True)

    def test_rejects_duplicate_sbom_file_entries(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, _ = self.copied_manifest(tmp)
            archive = Path(tmp) / "engineering-ai-data-1.0.2.zip"
            with __import__("zipfile").ZipFile(archive, "w") as bundle:
                bundle.writestr("engineering-ai-data/PRODUCT.json", json.dumps({"slug": "engineering-ai-data", "version": "1.0.2"}))
                bundle.writestr("engineering-ai-data/README.md", "test")
            sbom = Path(tmp) / "engineering-ai-data-1.0.2.spdx.json"
            sbom_tool.generate_sbom(archive, sbom, "engineering-ai-data", "1.0.2")
            document = json.loads(sbom.read_text(encoding="utf-8"))
            document["files"].append(document["files"][0])
            sbom.write_text(json.dumps(document), encoding="utf-8")
            archive_hash = hashlib.sha256(archive.read_bytes()).hexdigest()
            sbom_hash = hashlib.sha256(sbom.read_bytes()).hexdigest()
            sums = Path(tmp) / "SHA256SUMS"
            sums.write_text(f"{archive_hash}  {archive.name}\n{sbom_hash}  {sbom.name}\n", encoding="ascii")
            with self.assertRaisesRegex(tool.ValidationError, "duplicate file names"):
                tool.validate_solution_product(package_root, ROOT, "package-validated", archive, sums, sbom, clean_install=True)

    def test_rejects_package_path_escape_and_broken_domain_index(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, manifest = self.copied_manifest(tmp)
            manifest["solutions"][0]["entrypoint"] = "../outside.py"
            (package_root / "PRODUCT.json").write_text(json.dumps(manifest), encoding="utf-8")
            with self.assertRaisesRegex(tool.ValidationError, "unsafe file reference"):
                tool.validate_solution_product(package_root, ROOT, "package-validated", Path(tmp) / "fake.zip", Path(tmp) / "sums", clean_install=True)
            manifest["solutions"][0]["entrypoint"] = "src/aiops_signal_analyzer.py"
            manifest["domains"]["aiops"]["solutions"] = []
            (package_root / "PRODUCT.json").write_text(json.dumps(manifest), encoding="utf-8")
            with self.assertRaisesRegex(tool.ValidationError, "does not match executable solution"):
                tool.validate_solution_product(package_root, ROOT, "package-validated", Path(tmp) / "fake.zip", Path(tmp) / "sums", clean_install=True)

    def test_release_gate_requires_scan_and_sbom_before_review(self):
        with tempfile.TemporaryDirectory() as tmp:
            package_root, manifest = self.copied_manifest(tmp)
            manifest["solutions"][0]["status"] = "READY_FOR_REVIEW"
            manifest["solutions"][0]["verification"]["sourceTests"] = "PASS"
            manifest["solutions"][0]["verification"]["packageTests"] = "PASS"
            manifest["domains"]["aiops"]["status"] = "READY_FOR_REVIEW"
            (package_root / "PRODUCT.json").write_text(json.dumps(manifest), encoding="utf-8")
            archive = Path(tmp) / "engineering-ai-data-1.0.2.zip"
            archive.write_bytes(b"package bytes")
            digest = hashlib.sha256(archive.read_bytes()).hexdigest()
            sums = Path(tmp) / "SHA256SUMS"
            sums.write_text(f"{digest}  {archive.name}\n", encoding="ascii")
            with self.assertRaisesRegex(tool.ValidationError, "without a recorded security scan"):
                tool.validate_solution_product(package_root, ROOT, "package-validated", archive, sums, clean_install=True)


if __name__ == "__main__":
    unittest.main()
