import importlib.util
import tempfile
import unittest
from pathlib import Path

MODULE = Path(__file__).parents[1] / "src" / "env_contract_auditor.py"
SPEC = importlib.util.spec_from_file_location("env_contract_auditor", MODULE)
tool = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(tool)


class EnvContractTests(unittest.TestCase):
    def write_inputs(self, root, env, required="API_URL\nDATABASE_URL\n"):
        env_path, req_path = root / ".env", root / "required.txt"
        env_path.write_text(env, encoding="utf-8")
        req_path.write_text(required, encoding="utf-8")
        return env_path, req_path

    def test_reports_contract_mismatch_without_values(self):
        with tempfile.TemporaryDirectory() as tmp:
            paths = self.write_inputs(Path(tmp), "API_URL=https://service\nEXTRA=do-not-print-secret\n")
            result = tool.audit(*paths)
            self.assertEqual(["DATABASE_URL"], result["missing_keys"])
            self.assertEqual(["EXTRA"], result["unexpected_keys"])
            self.assertNotIn("do-not-print-secret", str(result))

    def test_finds_empty_placeholder_and_duplicate_keys(self):
        with tempfile.TemporaryDirectory() as tmp:
            paths = self.write_inputs(Path(tmp), "API_URL=\nAPI_URL=\nDATABASE_URL=change-me\n")
            result = tool.audit(*paths)
            self.assertEqual(["API_URL"], result["duplicate_keys"])
            self.assertEqual(["API_URL"], result["empty_keys"])
            self.assertEqual(["DATABASE_URL"], result["placeholder_keys"])

    def test_rejects_symlink_input(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            paths = self.write_inputs(root, "API_URL=x\nDATABASE_URL=y\n")
            link = root / "link"
            link.symlink_to(paths[0])
            with self.assertRaisesRegex(ValueError, "symlink"):
                tool.audit(link, paths[1])


if __name__ == "__main__":
    unittest.main()
