"""Render one commit-pinned Argo Application for review and Git-based promotion."""
import argparse
import json
import re
from urllib.parse import urlparse

ENVIRONMENTS = ("development", "test", "staging", "production")


def render(repository, environment, revision, previous=None):
    origin = urlparse(repository)
    if (origin.scheme != "https" or not origin.hostname or origin.username or origin.password
            or origin.query or origin.fragment or not origin.path or any(c.isspace() for c in repository)):
        raise ValueError("Provide an HTTPS Git repository URL without credentials")
    if environment not in ENVIRONMENTS or not re.fullmatch(r"[0-9a-f]{40}", revision):
        raise ValueError("Require a known environment and exact Git commit SHA")
    if previous is not None and (not re.fullmatch(r"[0-9a-f]{40}", previous) or previous == revision):
        raise ValueError("Previous revision must be a different reviewed commit")
    metadata = {"name": f"workload-{environment}", "namespace": "argocd"}
    if previous:
        metadata["annotations"] = {"engineering.example/previous-revision": previous}
    return {
        "apiVersion": "argoproj.io/v1alpha1", "kind": "Application", "metadata": metadata,
        "spec": {
            "project": "reviewed-workloads",
            "source": {"repoURL": repository, "targetRevision": revision, "path": "charts/workload",
                       "helm": {"valueFiles": [f"profiles/{environment}.yaml"]}},
            "destination": {"server": "https://kubernetes.default.svc", "namespace": f"workload-{environment}"},
        },
    }


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repository")
    parser.add_argument("environment", choices=ENVIRONMENTS)
    parser.add_argument("revision")
    parser.add_argument("--previous")
    args = parser.parse_args()
    try:
        print(json.dumps(render(args.repository, args.environment, args.revision, args.previous), indent=2))
    except ValueError as error:
        parser.exit(2, f"{error}\n")
