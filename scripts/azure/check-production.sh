#!/usr/bin/env bash
set -euo pipefail

case "${1:-}" in ''|--verify-protection) ;; *) exit 2 ;; esac
[[ "$GITHUB_REPOSITORY" == infinitystackk/engineering-products-platform &&
   "$GITHUB_REF" == refs/heads/main && "$GITHUB_EVENT_NAME" == workflow_dispatch &&
   "$GITHUB_REF_PROTECTED" == true && "$GITHUB_RUN_ATTEMPT" == 1 ]] || {
  echo "Expected a fresh dispatch from protected main in the production repository." >&2
  exit 1
}
: "${GH_TOKEN:?GitHub Actions read access unavailable}"
github_get() {
  curl --fail --silent --show-error --max-time 15 \
    --header "Authorization: Bearer $GH_TOKEN" --header 'Accept: application/vnd.github+json' "$1"
}
endpoint="$GITHUB_API_URL/repos/$GITHUB_REPOSITORY/environments/production"
if ! environment="$(github_get "$endpoint")" || ! jq -e '.name == "production"
  and .deployment_branch_policy.custom_branch_policies == true
  and any(.protection_rules[];
    .type == "required_reviewers" and .prevent_self_review == true and (.reviewers | length > 0))' \
  <<< "$environment" >/dev/null; then
  echo 'Production must have required reviewers, prevent self-review, and use a custom branch policy.' >&2
  exit 1
fi
if ! github_get "$endpoint/deployment-branch-policies?per_page=100" |
  jq -e '.total_count == 1 and .branch_policies[0].name == "main" and (.branch_policies[0].type // "branch") == "branch"' >/dev/null; then
  echo 'The production environment must allow only the main branch.' >&2
  exit 1
fi
[[ "${1:-}" != --verify-protection ]] || exit 0

: "${ACTIONS_ID_TOKEN_REQUEST_URL:?GitHub OIDC unavailable}"
: "${ACTIONS_ID_TOKEN_REQUEST_TOKEN:?GitHub OIDC unavailable}"
: "${ARM_CLIENT_ID:?missing Azure client ID}" "${ARM_TENANT_ID:?missing Azure tenant ID}"
: "${ARM_SUBSCRIPTION_ID:?missing Azure subscription ID}"
: "${AZURE_STATE_ACCOUNT:?missing state account}" "${AZURE_STATE_CONTAINER:?missing state container}"
: "${TF_VAR_resource_group:?missing deployment resource group}" "${TF_VAR_name_prefix:?missing resource prefix}"

# Verify a recorded approval, including when an administrator can bypass GitHub's waiting screen.
github_get "$GITHUB_API_URL/repos/$GITHUB_REPOSITORY/actions/runs/$GITHUB_RUN_ID/approvals" |
  jq -e --arg actor "$GITHUB_ACTOR" 'any(.[];
    .state == "approved" and (.user.login | type == "string" and ascii_downcase != ($actor | ascii_downcase))
    and any(.environments[]; .name == "production"))' >/dev/null
