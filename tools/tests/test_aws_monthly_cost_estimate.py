import importlib.util
import contextlib
import io
from dataclasses import replace
import sys
import unittest
from pathlib import Path


MODULE_PATH = Path(__file__).parents[1] / "aws_monthly_cost_estimate.py"
SPEC = importlib.util.spec_from_file_location("aws_monthly_cost_estimate", MODULE_PATH)
MODEL = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODEL
SPEC.loader.exec_module(MODEL)


class CostScenarioTests(unittest.TestCase):
    def test_scenarios_include_every_costed_service_and_gst(self):
        for scenario in MODEL.SCENARIOS:
            with self.subTest(scenario=scenario.name):
                costs = MODEL.estimate(scenario)
                self.assertGreater(costs["Estimated total"], costs["Subtotal before GST"])
                self.assertAlmostEqual(costs["Estimated total"], costs["Subtotal before GST"] * 1.18)
                for key in ("Amplify data transfer", "RDS PostgreSQL db.t4g.micro Single-AZ",
                            "On-demand ClamAV Lambda", "On-demand Product Factory Lambda",
                            "CloudWatch alarms", "Direct artifact download transfer",
                            "Secrets Manager endpoint data processing"):
                    self.assertIn(key, costs)

    def test_small_launch_matches_accepted_estimate(self):
        estimate = MODEL.estimate(MODEL.SCENARIOS[1])
        self.assertEqual(59.19, round(estimate["Estimated total"], 2))

    def test_higher_usage_costs_more_than_expected_usage(self):
        expected = MODEL.estimate(MODEL.SCENARIOS[1])["Estimated total"]
        high = MODEL.estimate(MODEL.SCENARIOS[2])["Estimated total"]
        self.assertGreater(high, expected)

    def test_secrets_manager_and_private_endpoint_are_costed(self):
        costs = MODEL.estimate(MODEL.SCENARIOS[0])
        self.assertEqual(0.40, costs["JWT Secrets Manager secret"])
        self.assertEqual(14.60, costs["Secrets Manager interface endpoint (two AZs)"])
        self.assertAlmostEqual(0.001, costs["Secrets Manager endpoint data processing"])

    def test_upper_planning_reference_guard_passes_accepted_scenarios(self):
        original = sys.argv
        try:
            sys.argv = [str(MODULE_PATH), "--enforce-upper-reference"]
            with contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(0, MODEL.main())
        finally:
            sys.argv = original

    def test_upper_planning_reference_guard_rejects_new_overage(self):
        original_argv = sys.argv
        original_scenarios = MODEL.SCENARIOS
        try:
            MODEL.SCENARIOS = (*original_scenarios[:-1], replace(original_scenarios[-1], factory_jobs=10_000))
            sys.argv = [str(MODULE_PATH), "--enforce-upper-reference"]
            with contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(2, MODEL.main())
        finally:
            MODEL.SCENARIOS = original_scenarios
            sys.argv = original_argv


if __name__ == "__main__":
    unittest.main()
