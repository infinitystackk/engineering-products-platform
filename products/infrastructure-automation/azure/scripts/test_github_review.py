"""Exercise GitHub approval verification using documented review response fields."""
import importlib.util
import io
import json
from pathlib import Path
import unittest
from unittest.mock import patch


spec = importlib.util.spec_from_file_location(
    "require_github_review", Path(__file__).with_name("require-github-review.py")
)
guard = importlib.util.module_from_spec(spec)
spec.loader.exec_module(guard)


class GitHubApprovalTests(unittest.TestCase):
    digest = "a" * 64

    def approval(self, **changes):
        return {
            "state": "approved",
            "comment": f"receipt:{self.digest}",
            "environments": [{"name": "infra-apply-dev"}],
            "user": {"id": 42, "type": "User"},
        } | changes

    def check(self, records, **variables):
        env = {
            "APPROVED_SHA256": self.digest,
            "REVIEW_ENVIRONMENT": "infra-apply-dev",
            "GITHUB_REPOSITORY": "owner/private-customer-repo",
            "GITHUB_RUN_ID": "123",
            "GITHUB_RUN_ATTEMPT": "1",
            "GITHUB_ACTOR_ID": "41",
            "GITHUB_EVENT_NAME": "workflow_dispatch",
            "GH_TOKEN": "mock",
        } | variables
        with patch.dict(guard.os.environ, env, clear=True):
            with patch.object(guard, "urlopen", return_value=io.BytesIO(json.dumps(records).encode())) as request:
                result = guard.main()
                if result:
                    self.assertEqual(
                        request.call_args.args[0].full_url,
                        "https://api.github.com/repos/owner/private-customer-repo/actions/runs/123/approvals",
                    )
                return result

    def test_accepts_independent_approval_for_current_run(self):
        self.assertTrue(self.check([self.approval()]))

    def test_refuses_self_approval_even_with_matching_receipt(self):
        self.assertFalse(self.check([self.approval(user={"id": 41, "type": "User"})]))

    def test_refuses_bot_or_invalid_actor(self):
        for reviewer in ({"id": 42, "type": "Bot"}, {"id": True, "type": "User"}):
            with self.subTest(reviewer=reviewer):
                self.assertFalse(self.check([self.approval(user=reviewer)]))
        self.assertFalse(self.check([self.approval()], GITHUB_ACTOR_ID=""))

    def test_retries_and_automatic_runs_cannot_reuse_review(self):
        self.assertFalse(self.check([self.approval()], GITHUB_RUN_ATTEMPT="2"))
        self.assertFalse(self.check([self.approval()], GITHUB_EVENT_NAME="push"))

    def test_protects_environment_and_receipt_and_respects_rejection(self):
        self.assertFalse(self.check([self.approval(environments=[{"name": "infra-apply-prod"}])]))
        self.assertFalse(self.check([self.approval(comment=f"receipt:{'b' * 64}")]))
        self.assertFalse(self.check([self.approval(), self.approval(state="rejected")]))


if __name__ == "__main__":
    unittest.main()
