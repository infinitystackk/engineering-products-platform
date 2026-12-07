"""Regression tests for exact artifact binding and destructive action denial."""
import json
from pathlib import Path
import tempfile
import unittest
from subprocess import CompletedProcess
from unittest.mock import Mock

import deploy


class DeploymentTests(unittest.TestCase):
    def test_policy_rejects_delete_and_related_state_operations(self):
        base = {"complete": True, "resource_changes": []}
        allowed = {"change": {"actions": ["create"]}}
        self.assertEqual({"create": 1}, deploy.review(base | {"resource_changes": [allowed]}))
        for entry in ({"change": {"actions": ["delete"]}},
                      {"change": {"actions": ["create", "delete"]}},
                      {"change": {"actions": ["create"], "importing": { "id": "test" }}},
                      allowed | {"previous_address": "azurerm_resource_group.old"},
                      allowed | {"deposed": "old"}):
            with self.subTest(entry=entry), self.assertRaises(ValueError):
                deploy.review(base | {"resource_changes": [entry]})
        for change in ({"complete": False}, {"errored": True}, {"resource_drift": [{}]}, {"deferred_changes": [{}]}):
            with self.subTest(change=change), self.assertRaises(ValueError):
                deploy.review(base | change)

    def test_post_apply_checks_configuration_convergence(self):
        terraform = Mock(return_value=CompletedProcess([], 0))
        variables = Path("foundation.tfvars.json")
        deploy.verify_convergence(terraform, variables)
        terraform.assert_called_once_with("plan", "-input=false", "-lock-timeout=60s",
                                          "-detailed-exitcode", f"-var-file={variables}", statuses=(0, 2))
        terraform.return_value = CompletedProcess([], 2)
        with self.assertRaisesRegex(ValueError, "post-apply plan still proposes changes"):
            deploy.verify_convergence(terraform, variables)

    def test_backend_rejects_cross_environment_and_extra_auth(self):
        with tempfile.TemporaryDirectory() as work:
            path = Path(work) / "backend.hcl"
            config = ('resource_group_name = "state"\nstorage_account_name = "customerstate"\n'
                      'container_name = "terraform-dev"\nkey = "foundation.tfstate"\n')
            path.write_text(config)
            deploy.check_backend(path, "foundation", "dev")
            with self.assertRaises(ValueError):
                deploy.check_backend(path, "foundation", "prod")
            with self.assertRaises(ValueError):
                deploy.check_backend(path, "application-platform", "dev")
            path.write_text(config + 'use_oidc = "false"\n')
            with self.assertRaises(ValueError):
                deploy.check_backend(path, "foundation", "dev")

    def test_receipt_is_bound_to_plan_config_and_exact_approval(self):
        with tempfile.TemporaryDirectory() as work:
            folder = Path(work)
            backend, variables, plan, receipt = [folder / name for name in ("backend", "variables", "plan", "receipt")]
            for path in (backend, variables, plan):
                path.write_bytes(b"reviewed")
            expected = deploy.receipt_data("a" * 40, "dev", "foundation", backend, variables, plan)
            receipt.write_text(json.dumps(expected))
            approved = deploy.sha(receipt)
            deploy.verify_receipt(receipt, approved, expected)
            for mismatch in ({"environment": "prod"}, {"commit": "b" * 40},
                             {"backendSha256": "b" * 64}, {"variablesSha256": "b" * 64},
                             {"savedPlanSha256": "b" * 64}):
                with self.subTest(mismatch=mismatch), self.assertRaises(ValueError):
                    deploy.verify_receipt(receipt, approved, expected | mismatch)
            with self.assertRaises(ValueError):
                deploy.verify_receipt(receipt, "c" * 64, expected)


if __name__ == "__main__":
    unittest.main()
