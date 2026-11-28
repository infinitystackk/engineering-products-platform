import importlib.util
import unittest
from unittest.mock import patch
from urllib.error import URLError
from pathlib import Path

MODULE = Path(__file__).parents[1] / "src" / "service_readiness_probe.py"
SPEC = importlib.util.spec_from_file_location("service_readiness_probe", MODULE)
tool = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(tool)


class FakeResponse:
    status = 204
    def __enter__(self): return self
    def __exit__(self, *args): return False
    def read(self, size): return b""


class ProbeTests(unittest.TestCase):
    def test_success_and_redacted_query(self):
        with patch.object(tool, "urlopen", return_value=FakeResponse()):
            result = tool.probe("https://example.test/health?token=private", attempts=1)
        self.assertTrue(result["healthy"])
        self.assertEqual("https://example.test/health", result["target"])
        self.assertNotIn("private", str(result))

    def test_retries_with_bounded_attempts(self):
        with patch.object(tool, "urlopen", side_effect=[URLError("offline"), FakeResponse()]) as call:
            result = tool.probe("http://localhost/health", attempts=2)
        self.assertTrue(result["healthy"])
        self.assertEqual(2, call.call_count)

    def test_rejects_userinfo_and_unbounded_timeout(self):
        with self.assertRaisesRegex(ValueError, "user information"):
            tool.probe("https://user:password@example.test/health")
        with self.assertRaisesRegex(ValueError, "timeout"):
            tool.probe("https://example.test/health", timeout=90)


if __name__ == "__main__":
    unittest.main()
