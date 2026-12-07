"""Reject deploy if the protected environment did not record the exact receipt approval."""
import json
import os
import re
from urllib.error import URLError
from urllib.request import Request, urlopen


def main():
    expected = os.environ["APPROVED_SHA256"]
    environment = os.environ["REVIEW_ENVIRONMENT"]
    repository = os.environ["GITHUB_REPOSITORY"]
    run_id = os.environ["GITHUB_RUN_ID"]
    actor_id = os.environ["GITHUB_ACTOR_ID"]
    if (os.environ["GITHUB_RUN_ATTEMPT"] != "1"
            or os.environ["GITHUB_EVENT_NAME"] != "workflow_dispatch"
            or not re.fullmatch(r"[1-9][0-9]*", actor_id)
            or not re.fullmatch(r"[a-f0-9]{64}", expected)
            or not re.fullmatch(r"infra-apply-(dev|test|staging|prod)", environment)
            or not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repository)
            or not re.fullmatch(r"[0-9]+", run_id)):
        return False
    request = Request(f"https://api.github.com/repos/{repository}/actions/runs/{run_id}/approvals", headers={
        "Authorization": "Bearer " + os.environ["GH_TOKEN"], "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
    })
    with urlopen(request, timeout=15) as response:
        reviews = json.load(response)
    selected = [review for review in reviews if any(env["name"] == environment
                for env in review["environments"])]
    if any(review["state"] != "approved" for review in selected):
        return False
    for review in selected:
        reviewer = review["user"]
        reviewer_id = reviewer["id"]
        if reviewer["type"] != "User" or type(reviewer_id) is not int or reviewer_id <= 0:
            return False
        if str(reviewer_id) == actor_id:
            return False
    return any(review.get("comment") == f"receipt:{expected}" for review in selected)


if __name__ == "__main__":
    try:
        approved = main()
    except (URLError, KeyError, ValueError, TypeError):
        approved = False
    if not approved:
        raise SystemExit("Missing authorized environment approval with the exact receipt fingerprint")
