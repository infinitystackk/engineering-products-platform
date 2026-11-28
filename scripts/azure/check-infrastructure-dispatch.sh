#!/usr/bin/env bash
set -euo pipefail

[[ "$GITHUB_REPOSITORY" == Ravi-kumar532/engineering-products-platform &&
   "$GITHUB_REF" == refs/heads/main && "$GITHUB_EVENT_NAME" == workflow_dispatch &&
   "$GITHUB_WORKFLOW_REF" == "$GITHUB_REPOSITORY/.github/workflows/azure-infrastructure.yml@refs/heads/main" ]] || {
  echo "Expected a manual dispatch of azure-infrastructure.yml from main." >&2
  exit 1
}
[[ "$GITHUB_RUN_ATTEMPT" == 1 ]] || {
  echo "Reruns are blocked. Use Run workflow on main with operation preflight and stack foundation." >&2
  exit 1
}
: "${GH_TOKEN:?workflow read token required}"
github_get() {
  curl --fail --silent --show-error --max-time 15 \
    --header "Authorization: Bearer $GH_TOKEN" --header 'Accept: application/vnd.github+json' \
    "$GITHUB_API_URL/repos/$GITHUB_REPOSITORY/$1"
}

if [[ "${1:-}" == cleanup-source ]]; then
  [[ "${CREATION_RUN:-}" =~ ^[0-9]+$ ]]
  github_get "actions/runs/$CREATION_RUN" |
    jq -e --arg sha "$GITHUB_SHA" --arg repo "$GITHUB_REPOSITORY" '
      .conclusion == "success" and .head_sha == $sha and .head_branch == "main"
      and .head_repository.full_name == $repo and .run_attempt == 1
      and .event == "workflow_dispatch" and .path == ".github/workflows/azure-infrastructure.yml"' >/dev/null
else
  : "${ARM_CLIENT_ID:?missing CLIENT_ID}" "${ARM_TENANT_ID:?missing TENANT_ID}" "${ARM_SUBSCRIPTION_ID:?missing SUBSCRIPTION_ID}"
  github_get 'actions/workflows?per_page=100' |
    jq -e '.total_count == 13 and (.workflows | length) == 13 and
      ([.workflows[] | select(.state == "active") | .path] == [".github/workflows/azure-infrastructure.yml"]) and
      ([.workflows[] | select(.state == "disabled_manually")] | length) == 12' >/dev/null || {
    echo "The required workflow freeze could not be verified." >&2
    exit 1
  }
fi
