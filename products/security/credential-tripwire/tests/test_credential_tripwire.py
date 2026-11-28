import importlib.util
import tempfile
import unittest
from pathlib import Path

MODULE = Path(__file__).parents[1] / "src" / "credential_tripwire.py"
SPEC = importlib.util.spec_from_file_location("credential_tripwire", MODULE)
tool = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(tool)


class ScannerTests(unittest.TestCase):
    def test_detects_and_redacts_secret(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            key = "api" + "_key"
            fake_value = "super-secret-" + "value-123456"
            (root / "app.py").write_text(f"{key} = '{fake_value}'\n", encoding="utf-8")
            report = tool.scan(root)
            self.assertEqual(1, report["finding_count"])
            self.assertNotIn("super-secret-value", str(report))
            self.assertEqual("[REDACTED]", report["findings"][0]["value"])

    def test_skips_vcs_and_symlinks(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / ".git").mkdir()
            key = "pass" + "word"
            fake_value = "secret-value-" + "123456789"
            (root / ".git" / "config").write_text(f"{key}='{fake_value}'", encoding="utf-8")
            self.assertEqual(0, tool.scan(root)["files_scanned"])

    def test_refuses_symlink_root(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "dir"
            root.mkdir()
            link = Path(tmp) / "link"
            link.symlink_to(root)
            with self.assertRaisesRegex(ValueError, "symlink"):
                tool.scan(link)


if __name__ == "__main__":
    unittest.main()
