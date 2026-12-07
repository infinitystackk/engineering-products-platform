"""Verify GitHub-owned preview evidence for the exact deployment under review."""

import argparse
from datetime import datetime, timedelta, timezone
import hashlib
import json
import os
import re
import sys
from urllib.request import Request, urlopen


REPOSITORY = "infinitystackk/engineering-products-platform"
WORKFLOW = ".github/workflows/azure-aks-marketplace-preview.yml"
DEPLOY_ENVIRONMENT = "marketplace-preview-deploy"
CHECK_STEP = "Run only the selected operation"
MAX_AGE = timedelta(hours=24)


def sha256(value):
    return hashlib.sha256(value.encode()).hexdigest()


def configuration_fingerprint(environment):
    fields = ("PREVIEW_NAMESPACE", "PREVIEW_BINDING_SHA256", "PREVIEW_API_DIGEST",
              "PREVIEW_WEB_DIGEST", "PREVIEW_IMAGE_PUBLIC_KEY")
    return sha256(json.dumps([environment[field] for field in fields], separators=(",", ":")))


def verify_preflight(run, jobs, sha, fingerprint, now):
    if (run.get("event") != "workflow_dispatch" or run.get("head_sha") != sha
        or run.get("head_branch") != "main" or run.get("path") != WORKFLOW
        or (run.get("head_repository") or {}).get("full_name") != REPOSITORY
        or run.get("status") != "completed" or run.get("conclusion") != "success"
        or run.get("run_attempt") != 1):
        raise ValueError("Preflight must be a successful first-attempt dispatch of this workflow on the exact main SHA")
    expected = f"preview-preflight-{fingerprint}"
    matching = [job for job in jobs if job.get("name") == expected]
    if len(matching) != 1 or matching[0].get("conclusion") != "success":
        raise ValueError("No successful preflight job matches the reviewed preview configuration")
    job = matching[0]
    if not any(step.get("name") == CHECK_STEP and step.get("conclusion") == "success"
               for step in job.get("steps", [])):
        raise ValueError("Preflight validation step did not succeed")
    completed = datetime.fromisoformat(job["completed_at"].replace("Z", "+00:00"))
    if not timedelta(0) <= now - completed <= MAX_AGE:
        raise ValueError("Preflight evidence is expired or has an invalid timestamp")


def verify_approval(reviews, preflight_run_id, schema_sha256):
    decisions = [review for review in reviews if any(environment.get("name") == DEPLOY_ENVIRONMENT
                 for environment in review.get("environments", []))]
    expected = f"preflight:{preflight_run_id} schema:{schema_sha256}"
    if not decisions or any(review.get("state") != "approved" for review in decisions) or not any(
            (review.get("comment") or "").strip() == expected for review in decisions):
        raise ValueError("Deploy approval must explicitly record the reviewed preflight run and schema evidence digest")


def github(path):
    request = Request(f"https://api.github.com/repos/{REPOSITORY}/actions/runs/{path}", headers={
        "Authorization": f"Bearer {os.environ['GH_TOKEN']}",
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
    })
    with urlopen(request, timeout=15) as response:
        return json.load(response)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("operation", choices=("fingerprint", "preflight", "deploy", "verify"))
    args = parser.parse_args()
    env = os.environ
    fingerprint = configuration_fingerprint(env)
    if args.operation == "fingerprint":
        print(fingerprint)
        return
    if fingerprint != env.get("PREVIEW_EVIDENCE_SHA256"):
        raise ValueError("Current preview configuration differs from the approved evidence fingerprint")
    if args.operation == "deploy":
        run_id = env.get("PREFLIGHT_RUN_ID", "")
        current = env["GITHUB_RUN_ID"]
        if not re.fullmatch(r"[1-9][0-9]{0,19}", run_id) or run_id == current:
            raise ValueError("Supply the ID of a separate successful preview preflight")
        schema = env.get("PREVIEW_SCHEMA_EVIDENCE_SHA256", "")
        if not re.fullmatch(r"[a-f0-9]{64}", schema):
            raise ValueError("Deploy requires the administrator-reviewed schema evidence SHA-256")
        run = github(run_id)
        jobs = github(f"{run_id}/attempts/1/jobs?per_page=100")["jobs"]
        verify_preflight(run, jobs, env["GITHUB_SHA"], fingerprint, datetime.now(timezone.utc))
        verify_approval(github(f"{current}/approvals"), run_id, schema)
    elif env.get("PREFLIGHT_RUN_ID"):
        raise ValueError("Supply preflight_run_id only for a deploy operation")


if __name__ == "__main__":
    try:
        main()
    except ValueError as error:
        print(f"Preview authorization denied: {error}", file=sys.stderr)
        sys.exit(1)
    except (OSError, KeyError, TypeError):
        print("Preview authorization denied: required configuration or GitHub evidence is unavailable", file=sys.stderr)
        sys.exit(1)
