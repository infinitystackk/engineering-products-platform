import importlib.util
import tempfile
import unittest
from pathlib import Path

MODULE = Path(__file__).parents[1] / "src" / "image_baseline_guard.py"
SPEC = importlib.util.spec_from_file_location("image_baseline_guard", MODULE)
tool = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(tool)


class DockerfileTests(unittest.TestCase):
    def test_reports_latest_root_remote_add_and_pipe_shell(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "Dockerfile"
            path.write_text("FROM node:latest\nADD https://example.test/a /a\nRUN curl https://x | sh\nUSER root\n", encoding="utf-8")
            findings = tool.inspect(path)["findings"]
            self.assertEqual({"base-image-pin", "remote-add", "pipe-to-shell", "non-root-user"}, {item["rule"] for item in findings})

    def test_accepts_versioned_image_and_nonroot(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "Dockerfile"
            path.write_text("FROM python:3.13-slim\nUSER 10001\n", encoding="utf-8")
            self.assertEqual([], tool.inspect(path)["findings"])

    def test_rejects_symlink(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "Dockerfile"
            path.write_text("FROM alpine:3.21\nUSER 1000\n", encoding="utf-8")
            link = Path(tmp) / "link"
            link.symlink_to(path)
            with self.assertRaisesRegex(ValueError, "symlink"):
                tool.inspect(link)


if __name__ == "__main__":
    unittest.main()
