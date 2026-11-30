"""Verify the separately approved, expiring migration-plan authorization."""
from datetime import datetime, timedelta, timezone
import json
import os
from pathlib import Path
import re


def validate(authorization, sha, run, pinned_run, now):
    if not isinstance(authorization, dict) or set(authorization) != {"sha", "expires_utc"}:
        return False
    expiry = authorization["expires_utc"]
    if (not re.fullmatch(r"[a-f0-9]{40}", sha)
            or authorization["sha"] != sha or run != pinned_run
            or not isinstance(expiry, str)
            or not re.fullmatch(r"[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z", expiry)):
        return False
    try:
        deadline = datetime.strptime(expiry, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=timezone.utc)
    except ValueError:
        return False
    return timedelta(0) < deadline - now <= timedelta(hours=24)


if __name__ == "__main__":
    try:
        authorization = json.loads(os.environ.get("AZURE_SOLO_MIGRATION_PLAN", ""))
        pinned = json.loads(Path("scripts/azure/migration-plan-candidate.json").read_text())["run"]
        approved = validate(authorization, os.environ.get("GITHUB_SHA", ""),
                            os.environ.get("CANDIDATE_RUN", ""), pinned, datetime.now(timezone.utc))
    except (ValueError, OSError, KeyError, TypeError):
        approved = False
    if not approved:
        raise SystemExit("Solo migration planning requires the approved main SHA, pinned candidate run, and an unexpired UTC deadline within 24 hours.")
