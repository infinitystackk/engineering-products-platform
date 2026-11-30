#!/usr/bin/env bash
set -euo pipefail
export LC_ALL=C

# Approved identity and deadline. The final main SHA must be authorized separately.
publisher_id=72733112
expires=2026-12-01T00:00:00Z
marker=refs/tags/azure-solo-publish-20261201T000000Z
repo=infinitystackk/engineering-products-platform

fail() { echo "Solo publish refused: $1" >&2; exit 1; }

[[ "${PUBLISH_OPERATION:-}" == publish ]] || fail 'operation must be publish'
[[ "${GITHUB_REPOSITORY:-}" == "$repo" &&
   "${GITHUB_WORKFLOW_REF:-}" == "$repo/.github/workflows/azure-production-deploy.yml@refs/heads/main" &&
   "${GITHUB_REF:-}" == refs/heads/main && "${GITHUB_REF_PROTECTED:-}" == true &&
   "${GITHUB_EVENT_NAME:-}" == workflow_dispatch && "${GITHUB_RUN_ATTEMPT:-}" == 1 ]] ||
  fail 'requires a fresh manual application workflow on protected main'
[[ "${GITHUB_ACTOR_ID:-}" == "$publisher_id" ]] || fail 'publisher account ID did not match'
[[ "${GITHUB_RUN_ID:-}" =~ ^[1-9][0-9]*$ ]] || fail 'invalid workflow run ID'
[[ "${SOLO_PUBLISH_APPROVED_SHA:-}" =~ ^[0-9a-f]{40}$ &&
   "${GITHUB_SHA:-}" == "$SOLO_PUBLISH_APPROVED_SHA" ]] || fail 'approved commit is missing, malformed, or mismatched'
now="$(date -u +%Y-%m-%dT%H:%M:%SZ)"
[[ "$now" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z$ && "$now" < "$expires" ]] ||
  fail 'exception expired or UTC clock unavailable'

github() {
  curl --fail --silent --show-error --max-time 15 \
    --header "Authorization: Bearer ${GH_TOKEN:?}" --header 'Accept: application/vnd.github+json' "$@"
}

api="https://api.github.com/repos/$repo"
if ! github "$api/branches/main" |
  jq -e --arg sha "$GITHUB_SHA" '.protected == true and .commit.sha == $sha' >/dev/null; then
  fail 'approved commit is no longer the protected main head'
fi
case "${1:-}" in
  --claim-solo-publish)
    create="$(jq -cn --arg ref "$marker" --arg sha "$GITHUB_SHA" '{ref:$ref,sha:$sha}')"
    # This is a create, not an update. GitHub rejects an existing ref atomically.
    if ! github --request POST --header 'Content-Type: application/json' --data "$create" "$api/git/refs" |
      jq -e --arg ref "$marker" --arg sha "$GITHUB_SHA" '.ref == $ref and .object.sha == $sha' >/dev/null; then
      fail 'marker already exists or could not be created; do not retry or delete the marker'
    fi
    printf 'claimed_run=%s\n' "$GITHUB_RUN_ID" >> "${GITHUB_OUTPUT:?}"
    printf 'Solo publish exception consumed by run %s at commit %s. Retain %s.\n' "$GITHUB_RUN_ID" "$GITHUB_SHA" "$marker"
    ;;
  ''|--verify-protection)
    [[ "${SOLO_PUBLISH_CLAIMED_RUN:-}" == "$GITHUB_RUN_ID" ]] || fail 'this run did not claim the marker'
    if ! github "$api/git/ref/${marker#refs/}" |
      jq -e --arg ref "$marker" --arg sha "$GITHUB_SHA" '.ref == $ref and .object.sha == $sha' >/dev/null; then
      fail 'claimed marker could not be verified'
    fi
    ;;
  *) fail 'invalid guard mode' ;;
esac
