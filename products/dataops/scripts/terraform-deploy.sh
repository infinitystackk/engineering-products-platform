#!/usr/bin/env bash
set -euo pipefail

provider="${1:?provider is required}"
operation="${2:?operation is required}"
state_key="${DATAOPS_STATE_KEY:?DATAOPS_STATE_KEY must be copied from the deployment target}"
root="infrastructure/terraform/dataops/providers/$provider"

case "$provider" in
  aws)
    terraform -chdir="$root" init -input=false \
      -backend-config="bucket=${DATAOPS_AWS_STATE_BUCKET:?}" \
      -backend-config="key=$state_key" \
      -backend-config="region=${DATAOPS_AWS_REGION:?}" \
      -backend-config="encrypt=true" \
      -backend-config="use_lockfile=true"
    ;;
  azure)
    terraform -chdir="$root" init -input=false \
      -backend-config="resource_group_name=${DATAOPS_AZURE_STATE_RESOURCE_GROUP:?}" \
      -backend-config="storage_account_name=${DATAOPS_AZURE_STATE_ACCOUNT:?}" \
      -backend-config="container_name=${DATAOPS_AZURE_STATE_CONTAINER:?}" \
      -backend-config="key=$state_key" \
      -backend-config="use_cli=true" \
      -backend-config="use_azuread_auth=true"
    ;;
  gcp)
    prefix="${state_key%/terraform.tfstate}"
    terraform -chdir="$root" init -input=false \
      -backend-config="bucket=${DATAOPS_GCP_STATE_BUCKET:?}" \
      -backend-config="prefix=$prefix"
    ;;
  *)
    echo "Unsupported DataOps provider: $provider" >&2
    exit 2
    ;;
esac

terraform -chdir="$root" fmt -check .
terraform -chdir="$root" validate -no-color
plan_file="$(mktemp "${TMPDIR:-/tmp}/dataops-plan.XXXXXX")"
trap 'rm -f "$plan_file"' EXIT
terraform -chdir="$root" plan -input=false -out="$plan_file"

if [[ "$operation" == "apply" ]]; then
  terraform -chdir="$root" apply -input=false -auto-approve "$plan_file"
elif [[ "$operation" == "plan" ]]; then
  echo "Plan completed. No cloud resources were changed."
else
  echo "Unsupported operation: $operation" >&2
  exit 2
fi
