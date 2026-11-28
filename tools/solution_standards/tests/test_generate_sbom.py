import importlib.util
import json
import tempfile
import unittest
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SPEC = importlib.util.spec_from_file_location("solution_standards_sbom", ROOT / "tools/solution_standards/generate_sbom.py")
tool = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(tool)


class SbomTests(unittest.TestCase):
    def make_archive(self, path, package_bytes=b"source"):
        with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED) as bundle:
            bundle.writestr("sample-tool/PRODUCT.json", json.dumps({"slug": "sample-tool", "version": "1.0.0"}))
            bundle.writestr("sample-tool/src/main.py", package_bytes)

    def test_generates_reproducible_spdx_inventory_bound_to_archive_digest(self):
        with tempfile.TemporaryDirectory() as tmp:
            archive = Path(tmp) / "sample-tool-1.0.0.zip"
            output = Path(tmp) / "sbom.json"
            self.make_archive(archive)
            first = tool.generate_sbom(archive, output, "sample-tool", "1.0.0")
            second = tool.generate_sbom(archive, output, "sample-tool", "1.0.0")
        self.assertEqual("SPDX-2.3", first["spdxVersion"])
        self.assertEqual(first, second)
        self.assertEqual(2, len(first["files"]))
        package_digest = first["packages"][0]["checksums"][0]["checksumValue"]
        self.assertEqual(64, len(package_digest))

    def test_refuses_to_rebind_existing_sbom_to_different_archive(self):
        with tempfile.TemporaryDirectory() as tmp:
            archive = Path(tmp) / "sample-tool-1.0.0.zip"
            output = Path(tmp) / "sbom.json"
            self.make_archive(archive)
            tool.generate_sbom(archive, output, "sample-tool", "1.0.0")
            self.make_archive(archive, b"changed")
            with self.assertRaisesRegex(ValueError, "immutable SBOM"):
                tool.generate_sbom(archive, output, "sample-tool", "1.0.0")

    def test_rejects_unsafe_archive_member(self):
        with tempfile.TemporaryDirectory() as tmp:
            archive = Path(tmp) / "sample-tool-1.0.0.zip"
            output = Path(tmp) / "sbom.json"
            with zipfile.ZipFile(archive, "w") as bundle:
                bundle.writestr("../outside", b"bad")
            with self.assertRaisesRegex(ValueError, "unsafe archive entry"):
                tool.generate_sbom(archive, output, "sample-tool", "1.0.0")


if __name__ == "__main__":
    unittest.main()
