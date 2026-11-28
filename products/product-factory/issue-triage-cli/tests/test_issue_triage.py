import importlib.util
import tempfile
import unittest
from datetime import datetime, timezone
from pathlib import Path

MODULE_PATH = Path(__file__).parents[1] / "src" / "issue_triage.py"
SPEC = importlib.util.spec_from_file_location("issue_triage", MODULE_PATH)
issue_triage = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(issue_triage)


class IssueTriageTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.path = Path(self.temp.name) / "issues.csv"

    def tearDown(self):
        self.temp.cleanup()

    def test_counts_open_closed_stale_and_labels_reproducibly(self):
        self.path.write_text(
            "number,title,state,labels,created_at,updated_at,comments\n"
            "1,private title one,open,bug;ops,2026-10-01T00:00:00Z,2026-10-10T00:00:00Z,2\n"
            "2,private title two,open,bug,2026-11-20T00:00:00Z,2026-11-24T00:00:00Z,0\n"
            "3,private title three,closed,ops,2026-10-01T00:00:00Z,2026-11-01T00:00:00Z,1\n",
            encoding="utf-8",
        )
        report = issue_triage.analyze(
            self.path, 30, datetime(2026, 11, 25, tzinfo=timezone.utc)
        )
        self.assertEqual((3, 2, 1, 1), (report["input_rows"], report["open_issues"], report["closed_issues"], report["stale_open_issues"]))
        self.assertEqual({"label": "bug", "count": 2}, report["top_labels"][0])
        self.assertNotIn("private title", str(report))

    def test_rejects_missing_columns(self):
        self.path.write_text("number,title\n1,test\n", encoding="utf-8")
        with self.assertRaises(issue_triage.InputError):
            issue_triage.analyze(self.path, 30, datetime.now(timezone.utc))

    def test_requires_timezone_for_created_and_updated_dates(self):
        self.path.write_text(
            "number,title,state,labels,created_at,updated_at,comments\n"
            "1,test,open,bug,2026-10-01,2026-10-10T00:00:00Z,2\n",
            encoding="utf-8",
        )
        with self.assertRaisesRegex(issue_triage.InputError, "created_at must include"):
            issue_triage.analyze(self.path, 30, datetime.now(timezone.utc))

    def test_rejects_symbolic_link_input(self):
        target = Path(self.temp.name) / "target.csv"
        target.write_text("", encoding="utf-8")
        self.path.symlink_to(target)
        with self.assertRaisesRegex(issue_triage.InputError, "symbolic-link"):
            issue_triage.analyze(self.path, 30, datetime.now(timezone.utc))


if __name__ == "__main__":
    unittest.main()
