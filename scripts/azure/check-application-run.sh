#!/usr/bin/env bash
set -euo pipefail

workflow=".github/workflows/azure-production-deploy.yml"
endpoint="${GITHUB_API_URL:?}/repos/${GITHUB_REPOSITORY:?}/actions"
: "${GH_TOKEN:?GitHub Actions read access unavailable}"

github_get() {
  curl --fail --silent --show-error --max-time 15 \
    --header "Authorization: Bearer $GH_TOKEN" --header 'Accept: application/vnd.github+json' "$endpoint/$1"
}

case "${1:?operation required}" in
  unused-publish)
    runs="$(github_get "workflows/azure-production-deploy.yml/runs?branch=main&event=workflow_dispatch&status=success&head_sha=$GITHUB_SHA&per_page=100")"
    jq -e '(.workflow_runs | type == "array") and (.total_count == (.workflow_runs | length))' \
      <<< "$runs" >/dev/null || {
      echo 'Could not establish whether an image candidate already exists for this commit.' >&2
      exit 1
    }
    existing="$(jq -r '[.workflow_runs[] | select(.display_title == "Azure app publish")][0].id // empty' <<< "$runs")"
    if [[ -n "$existing" ]]; then
      echo "Reuse the signed candidate from successful publication run $existing for this commit." >&2
      exit 1
    fi
    ;;
  published|published-migration-plan|migrated)
    [[ "${CANDIDATE_RUN:-}" =~ ^[0-9]+$ ]] || { echo 'Provide the candidate publication run ID.' >&2; exit 1; }
    run="$CANDIDATE_RUN"
    title="Azure app publish"
    source_sha="$GITHUB_SHA"
    if [[ "$1" == published-migration-plan ]]; then
      [[ "${PUBLISH_OPERATION:-}" == plan-migration ]] || exit 2
      source_sha="$(jq -er --arg run "$run" 'select(.run == $run) | .commit | select(test("^[0-9a-f]{40}$"))' \
        scripts/azure/migration-plan-candidate.json)"
    fi
    if [[ "$1" == migrated ]]; then
      [[ "${MIGRATION_RUN:-}" =~ ^[0-9]+$ ]] || { echo 'Provide the successful migration run ID.' >&2; exit 1; }
      run="$MIGRATION_RUN"
      title="Azure app apply-migration candidate $CANDIDATE_RUN"
    fi
    github_get "runs/$run" |
      jq -e --arg repo "$GITHUB_REPOSITORY" --arg sha "$source_sha" --arg path "$workflow" --arg title "$title" '
        .conclusion == "success" and .run_attempt == 1 and .event == "workflow_dispatch"
        and .head_branch == "main" and .head_sha == $sha and .head_repository.full_name == $repo
        and .path == $path and .display_title == $title' >/dev/null || {
      echo "Run $run did not prove $title for the expected source commit." >&2
      exit 1
    }
    ;;
  *) exit 2 ;;
esac
