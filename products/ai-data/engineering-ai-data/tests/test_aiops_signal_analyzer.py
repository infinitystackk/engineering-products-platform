import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

MODULE = Path(__file__).parents[1] / "src" / "aiops_signal_analyzer.py"
SPEC = importlib.util.spec_from_file_location("aiops_signal_analyzer", MODULE)
tool = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(tool)


class AnalyzerTests(unittest.TestCase):
    def write_csv(self, directory, body):
        path = Path(directory) / "metrics.csv"
        path.write_text(body, encoding="utf-8")
        return path

    def test_detects_and_correlates_with_explainable_low_confidence_leads(self):
        body = "timestamp,service,metric,value,unit\n"
        for minute, value in enumerate([1, 1, 1, 100]):
            body += f"2026-01-01T00:{minute:02d}:00Z,checkout,latency,{value},ms\n"
        for minute, value in enumerate([5, 5, 5, 50]):
            body += f"2026-01-01T00:{minute + 1:02d}:00Z,payments,latency,{value},ms\n"
        with tempfile.TemporaryDirectory() as tmp:
            path = self.write_csv(tmp, body)
            report = tool.analyze(path)
        self.assertEqual(2, report["anomalyCount"])
        self.assertEqual(1, report["incidentCount"])
        incident = report["incidents"][0]
        self.assertEqual(["checkout", "payments"], incident["services"])
        self.assertEqual("checkout", incident["rootCauseCandidates"][0]["service"])
        self.assertEqual("low", incident["rootCauseCandidates"][0]["confidence"])
        self.assertEqual("not-executed", incident["remediation"]["status"])
        json.dumps(report, allow_nan=False)

    def test_zero_mad_series_reports_flatline_outlier_as_json_safe(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = self.write_csv(tmp, "timestamp,service,metric,value\n" + "".join(
                f"2026-01-01T00:0{i}:00Z,api,errors,{value}\n" for i, value in enumerate([0, 0, 0, 4])))
            report = tool.analyze(path)
        anomaly = report["incidents"][0]["anomalies"][0]
        self.assertIsNone(anomaly["modifiedZScore"])
        self.assertIn("flat median", anomaly["reason"])

    def test_rejects_timezone_free_values_bad_values_and_invalid_threshold(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = self.write_csv(tmp, "timestamp,service,metric,value\n2026-01-01,api,cpu,NaN\n")
            with self.assertRaisesRegex(ValueError, "timezone"):
                tool.analyze(path)
            path = self.write_csv(tmp, "timestamp,service,metric,value\n2026-01-01T00:00:00Z,api,cpu,NaN\n")
            with self.assertRaisesRegex(ValueError, "finite"):
                tool.analyze(path)
            with self.assertRaisesRegex(ValueError, "threshold"):
                tool.analyze(path, threshold=0)

    def test_rejects_missing_columns_and_existing_output(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = self.write_csv(tmp, "service,value\napi,2\n")
            with self.assertRaisesRegex(ValueError, "missing required"):
                tool.analyze(path)
            output = Path(tmp) / "report.json"
            output.write_text("keep", encoding="utf-8")
            self.assertEqual(2, tool.main([str(path), "--output", str(output)]))
            self.assertEqual("keep", output.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
