"""Focused authorization regression tests without GitHub or Azure access."""

from datetime import datetime, timedelta, timezone
import runpy
from pathlib import Path
import unittest

code = runpy.run_path(Path(__file__).with_name("preview-deploy-evidence.py"))
verify = code["verify_preflight"]
approve = code["verify_approval"]


class EvidenceTests(unittest.TestCase):
    def setUp(self):
        self.now = datetime(2026, 12, 7, 0, tzinfo=timezone.utc)
        self.sha = "a" * 40
        self.fingerprint = "b" * 64
        self.run = dict(event="workflow_dispatch", head_sha=self.sha, head_branch="main",
                        path=code["WORKFLOW"], head_repository={"full_name": code["REPOSITORY"]},
                        status="completed", conclusion="success", run_attempt=1)
        self.job = dict(name=f"preview-preflight-{self.fingerprint}", conclusion="success",
                        completed_at=self.now.isoformat(), steps=[dict(name=code["CHECK_STEP"], conclusion="success")])

    def test_authoritative_success(self):
        verify(self.run, [self.job], self.sha, self.fingerprint, self.now)
        approve([{"state": "approved", "comment": "preflight:100 schema:" + self.fingerprint,
                  "environments": [{"name": code["DEPLOY_ENVIRONMENT"]}]}], "100", self.fingerprint)

    def test_reject_wrong_run_or_missing_job_evidence(self):
        for changes in ({"head_sha": "c" * 40}, {"run_attempt": 2}, {"path": "other.yml"},
                        {"conclusion": "failure"}, {"event": "push"}, {"head_branch": "other"},
                        {"head_repository": {"full_name": "other/repository"}}):
            with self.subTest(changes=changes), self.assertRaises(ValueError):
                verify(self.run | changes, [self.job], self.sha, self.fingerprint, self.now)
        for jobs in ([], [self.job, self.job], [self.job | {"name": "preview-deploy-" + self.fingerprint}],
                     [self.job | {"name": "preview-preflight-" + "c" * 64}],
                     [self.job | {"steps": []}]):
            with self.subTest(jobs=jobs), self.assertRaises(ValueError):
                verify(self.run, jobs, self.sha, self.fingerprint, self.now)

    def test_reject_stale_or_future_evidence(self):
        for offset in (timedelta(hours=-24, seconds=-1), timedelta(seconds=1)):
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                verify(self.run, [self.job | {"completed_at": (self.now + offset).isoformat()}],
                       self.sha, self.fingerprint, self.now)

    def test_reject_missing_wrong_or_rejected_approval(self):
        for decisions in ([], [{"state": "approved", "environments": [{"name": "marketplace-preview"}]}],
                          [{"state": "rejected", "environments": [{"name": code["DEPLOY_ENVIRONMENT"]}]}],
                          [{"state": "approved", "comment": "preflight:999 schema:" + self.fingerprint,
                            "environments": [{"name": code["DEPLOY_ENVIRONMENT"]}]}]):
            with self.subTest(decisions=decisions), self.assertRaises(ValueError):
                approve(decisions, "100", self.fingerprint)

    def test_configuration_fingerprint_changes_with_each_bound_field(self):
        fields = ("PREVIEW_NAMESPACE", "PREVIEW_BINDING_SHA256", "PREVIEW_API_DIGEST",
                  "PREVIEW_WEB_DIGEST", "PREVIEW_IMAGE_PUBLIC_KEY")
        configuration = dict.fromkeys(fields, "initial")
        fingerprint = code["configuration_fingerprint"](configuration)
        for field in fields:
            with self.subTest(field=field):
                self.assertNotEqual(fingerprint, code["configuration_fingerprint"](configuration | {field: "changed"}))


if __name__ == "__main__":
    unittest.main()
