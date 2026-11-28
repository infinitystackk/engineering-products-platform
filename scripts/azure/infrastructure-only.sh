#!/usr/bin/env bash
set -euo pipefail

case "${OPERATION:?}" in preflight|plan|apply) ;; *) exit 2 ;; esac
case "${STACK:?}" in foundation|migration|release) ;; *) exit 2 ;; esac
[[ "$AZURE_STATE_ACCOUNT" == tfstaterk && "$AZURE_STATE_CONTAINER" == tfstate ]]
account=(--account-name "$AZURE_STATE_ACCOUNT" --container-name "$AZURE_STATE_CONTAINER" --auth-mode login)

if [[ "$OPERATION" == preflight ]]; then
  az storage container show --account-name "$AZURE_STATE_ACCOUNT" --name "$AZURE_STATE_CONTAINER" --auth-mode login \
    --query '{name:name,publicAccess:properties.publicAccess}' --output json
  az storage account show --name "$AZURE_STATE_ACCOUNT" --resource-group "$TF_VAR_resource_group" \
    --query '{region:primaryLocation,sku:sku.name,https:enableHttpsTrafficOnly,tls:minimumTlsVersion,sharedKeys:allowSharedKeyAccess,encryption:encryption.services.blob.enabled}' --output json
  az storage account blob-service-properties show --account-name "$AZURE_STATE_ACCOUNT" \
    --resource-group "$TF_VAR_resource_group" \
    --query '{versioning:isVersioningEnabled,blobSoftDelete:deleteRetentionPolicy,containerSoftDelete:containerDeleteRetentionPolicy}' --output json
  az storage blob list "${account[@]}" --num-results '*' --include v \
    --query '[].{key:name,version:versionId,lease:properties.lease}' --output json
  exit 0
fi

key="$STACK.tfstate"
if ! metadata="$(az storage blob show "${account[@]}" --name "$key" --output json)"; then
  echo "Cannot verify existing $key in tfstaterk/tfstate. Stop without initializing Terraform." >&2
  exit 1
fi
jq -e '.properties.lease.status == "unlocked" and .properties.lease.state == "available"' <<< "$metadata" >/dev/null || {
  echo "Existing $key is leased or its lease status could not be verified." >&2
  exit 1
}
[[ "${EXPECTED_STATE_LINEAGE:-}" =~ ^[a-fA-F0-9-]{36}$ && "${EXPECTED_STATE_SERIAL:-}" =~ ^[0-9]+$ ]] || {
  echo "Provide the lineage and serial from the approved existing state inventory." >&2
  exit 1
}
if [[ "$OPERATION" == apply ]]; then
  [[ "${REVIEWED_PLAN_SHA256:-}" =~ ^[a-f0-9]{64}$ ]] || {
    echo "Apply requires the fingerprint from the reviewed plan and explicit spend approval." >&2
    exit 1
  }
fi

case "$STACK" in
  foundation)
    : "${TF_VAR_database_admin_password:?Missing existing PostgreSQL admin password secret}"
    ;;
  migration|release)
    [[ "${API_DIGEST:-}" =~ ^sha256:[a-f0-9]{64}$ ]]
    if [[ "$STACK" == release ]]; then
      [[ "${WEB_DIGEST:-}" =~ ^sha256:[a-f0-9]{64}$ ]]
      export TF_VAR_image_digests
      TF_VAR_image_digests="$(jq -cn --arg api "$API_DIGEST" --arg web "$WEB_DIGEST" '{api:$api,web:$web}')"
    else
      export TF_VAR_api_digest="$API_DIGEST"
    fi
    ;;
esac

umask 077
scratch="$(mktemp -d "${RUNNER_TEMP:?}/azure-infra.XXXXXXXX")"
trap 'rm -rf -- "$scratch"' EXIT
tf=(terraform "-chdir=infrastructure/terraform/azure/$STACK")
"${tf[@]}" init -input=false -lockfile=readonly \
  "-backend-config=storage_account_name=$AZURE_STATE_ACCOUNT" \
  "-backend-config=container_name=$AZURE_STATE_CONTAINER" "-backend-config=key=$key"
"${tf[@]}" state pull | jq -e --arg lineage "$EXPECTED_STATE_LINEAGE" --arg serial "$EXPECTED_STATE_SERIAL" \
  '.lineage == $lineage and (.serial | tostring) == $serial' >/dev/null || {
  echo 'Existing state does not match the reviewed lineage and serial.' >&2
  exit 1
}

if ! "${tf[@]}" plan -input=false -lock-timeout=30s -out="$scratch/review.tfplan" >"$scratch/plan.log" 2>&1; then
  echo "Terraform plan failed for $STACK. The runner discarded raw diagnostics to avoid revealing secrets." >&2
  exit 1
fi

"${tf[@]}" show -json "$scratch/review.tfplan" >"$scratch/plan.json"
fingerprint="$(
  { printf '%s\n' "$GITHUB_SHA" "$STACK" "$EXPECTED_STATE_LINEAGE" "$EXPECTED_STATE_SERIAL"
    jq -cS 'del(.timestamp)' "$scratch/plan.json"
  } | sha256sum | cut -d ' ' -f 1
)"
{
  printf '### Azure infrastructure · %s\n\n' "$STACK"
  printf 'Source commit: `%s`\n\nPlan fingerprint: `%s`\n\n' "$GITHUB_SHA" "$fingerprint"
  printf '| Address | Actions | Proposed SKU or tier |\n|---|---|---|\n'
  jq -r '.resource_changes[]? | select(.change.actions != ["no-op"]) |
    [.address, (.change.actions | join(", ")), (.change.after |
      if type == "object" then (.sku_name // .sku // .account_tier // "") else "" end |
      if type == "string" then . else "" end)] | "| " + join(" | ") + " |"' "$scratch/plan.json"
} >> "$GITHUB_STEP_SUMMARY"

jq -e 'all(.resource_changes[]?; (.change.actions | index("delete")) == null and .change.importing == null)' \
  "$scratch/plan.json" >/dev/null || {
  echo "Plan includes a deletion, replacement or import. Apply prohibited." >&2
  exit 1
}
[[ "$OPERATION" == apply ]] || exit 0
[[ "$fingerprint" == "$REVIEWED_PLAN_SHA256" ]] || {
  echo "Replanned changes differ from the approved fingerprint. Apply prohibited." >&2
  exit 1
}
if ! "${tf[@]}" apply -input=false -lock-timeout=30s "$scratch/review.tfplan" >"$scratch/apply.log" 2>&1; then
  echo "Terraform apply failed for $STACK. Inspect Azure and state before retrying." >&2
  exit 1
fi
"${tf[@]}" state pull | jq -e --arg lineage "$EXPECTED_STATE_LINEAGE" \
  'select(.lineage == $lineage) | {lineage,serial,resource_count:(.resources|length)}'
printf '\nTerraform apply completed. See the production preflight for independent Azure verification.\n' >> "$GITHUB_STEP_SUMMARY"
