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
  and (.protection_rules | type == "array")' <<< "$environment" >/dev/null; then
  echo 'Production must use a custom branch policy.' >&2
  exit 1
fi
if ! github_get "$endpoint/deployment-branch-policies?per_page=100" |
  jq -e '.total_count == 1 and .branch_policies[0].name == "main" and (.branch_policies[0].type // "branch") == "branch"' >/dev/null; then
  echo 'The production environment must allow only the main branch.' >&2
  exit 1
fi
solo_authorized=false
if ! jq -e 'any(.protection_rules[];
    .type == "required_reviewers" and .prevent_self_review == true and (.reviewers | length > 0))'   <<< "$environment" >/dev/null; then
  if [[ "${GITHUB_ACTOR_ID:-}" != 72733112 ||
        "${GITHUB_WORKFLOW_REF:-}" != "$GITHUB_REPOSITORY/.github/workflows/azure-production-deploy.yml@refs/heads/main" ]] ||
    ! jq -e 'all(.protection_rules[]; .type != "required_reviewers")' <<< "$environment" >/dev/null; then
    echo 'Production requires a valid independent approval or an authorized solo operation.' >&2
    exit 1
  fi
  case "${PUBLISH_OPERATION:-}" in
    publish)
      [[ "${AZURE_SOLO_PUBLISH_ENABLED:-}" == true ]] || { echo 'Standing solo publication is disabled.' >&2; exit 1; }
      ;;
    plan-migration)
      [[ -z "${1:-}" ]] || { echo 'Solo migration planning requires the production job.' >&2; exit 1; }
      python3 scripts/azure/check-solo-migration-plan.py
      ;;
    inspect-foundation-recovery|plan-foundation-refresh|plan-foundation-imports|plan-aks-foundation)
      [[ -z "${1:-}" && "${AZURE_FOUNDATION_RECOVERY_SHA:-}" == "$GITHUB_SHA" ]] || {
        echo 'Read-only foundation recovery requires the approved main SHA.' >&2
        exit 1
      }
      ;;
    *) echo 'No solo authorization for this production operation.' >&2; exit 1 ;;
  esac
  if [[ ! "${GITHUB_SHA:-}" =~ ^[0-9a-f]{40}$ ]] ||
    ! github_get "$GITHUB_API_URL/repos/$GITHUB_REPOSITORY/branches/main" |
      jq -e --arg sha "$GITHUB_SHA" '.protected == true and .commit.sha == $sha' >/dev/null; then
    echo 'Solo authorization requires the current protected main commit.' >&2
    exit 1
  fi
  solo_authorized=true
  printf 'Solo authorization permits %s by GitHub account 72733112.\n' "$PUBLISH_OPERATION"
fi
[[ "${1:-}" != --verify-protection ]] || exit 0

: "${ACTIONS_ID_TOKEN_REQUEST_URL:?GitHub OIDC unavailable}"
: "${ACTIONS_ID_TOKEN_REQUEST_TOKEN:?GitHub OIDC unavailable}"
: "${ARM_CLIENT_ID:?missing Azure client ID}" "${ARM_TENANT_ID:?missing Azure tenant ID}"
: "${ARM_SUBSCRIPTION_ID:?missing Azure subscription ID}"
: "${AZURE_STATE_ACCOUNT:?missing state account}" "${AZURE_STATE_CONTAINER:?missing state container}"
: "${TF_VAR_resource_group:?missing deployment resource group}" "${TF_VAR_name_prefix:?missing resource prefix}"

[[ "$solo_authorized" == false ]] || exit 0

# Verify a recorded approval, including when an administrator can bypass GitHub's waiting screen.
github_get "$GITHUB_API_URL/repos/$GITHUB_REPOSITORY/actions/runs/$GITHUB_RUN_ID/approvals" |
  jq -e --arg actor "$GITHUB_ACTOR" 'any(.[];
    .state == "approved" and (.user.login | type == "string" and ascii_downcase != ($actor | ascii_downcase))
    and any(.environments[]; .name == "production"))' >/dev/null
