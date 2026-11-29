#!/usr/bin/env bash
set -euo pipefail

job="$(bash scripts/azure/terraform-stack.sh migration output -raw job_id)"
# Trigger the existing Terraform-managed job without overriding its template.
execution="$(az containerapp job start --ids "$job" --only-show-errors --query name --output tsv)"
[[ "$execution" =~ ^[a-zA-Z0-9.-]+$ ]] || {
  echo "Azure did not return a migration execution name." >&2
  exit 1
}
for attempt in {1..75}; do
  result="$(az containerapp job execution show --name "${job##*/}" --resource-group "$TF_VAR_resource_group" \
    --job-execution-name "$execution" --only-show-errors --query properties.status --output tsv)"
  case "$result" in
    Succeeded)
      printf 'Database migration execution `%s` succeeded.\n' "$execution" | tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"
      exit 0
      ;;
    Processing|Running|Unknown|Pending) sleep 10 ;;
    *) echo "Migration execution $execution ended with status $result." >&2; exit 1 ;;
  esac
done
echo "Migration execution did not finish within the allowed time." >&2
exit 1
