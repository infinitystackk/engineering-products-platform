#!/usr/bin/env bash
set -euo pipefail

case "${OPERATION:?}" in preflight|plan|apply|cleanup-plan|cleanup) ;; *) exit 2 ;; esac
case "${STACK:?}" in foundation|migration|release) ;; *) exit 2 ;; esac
[[ "$AZURE_STATE_ACCOUNT" == tfstaterk && "$AZURE_STATE_CONTAINER" == tfstate ]]
export TF_VAR_location=westindia
storage="$(az storage account show --name "$AZURE_STATE_ACCOUNT" --resource-group "$TF_VAR_resource_group" \
  --query '{id:id,region:primaryLocation,https:enableHttpsTrafficOnly,tls:minimumTlsVersion,publicBlobs:allowBlobPublicAccess,sharedKeys:allowSharedKeyAccess,encryption:encryption.services.blob.enabled}' --output json)"
expected_account="/subscriptions/$ARM_SUBSCRIPTION_ID/resourceGroups/$TF_VAR_resource_group/providers/Microsoft.Storage/storageAccounts/$AZURE_STATE_ACCOUNT"
jq -e --arg id "$expected_account" '(.id|ascii_downcase) == ($id|ascii_downcase) and .https and .encryption and
  (.tls == "TLS1_2" or .tls == "TLS1_3")' <<< "$storage" >/dev/null || {
  echo 'State storage does not match the required account scope or transport and encryption settings.' >&2
  exit 1
}

container_args=(--account-name "$AZURE_STATE_ACCOUNT" --name "$AZURE_STATE_CONTAINER" --auth-mode login)
auth_mode=login
if ! container="$(az storage container show "${container_args[@]}" \
  --query '{name:name,publicAccess:properties.publicAccess}' -o json 2>/dev/null)"; then
  if [[ -z "${BACKEND_STORAGE_KEY:-}" ]] || ! jq -e '.sharedKeys != false' <<< "$storage" >/dev/null; then
    echo 'OIDC could not read the backend container and no permitted backend key fallback is configured.' >&2
    exit 1
  fi
  auth_mode=key
  export AZURE_STORAGE_KEY="$BACKEND_STORAGE_KEY" ARM_ACCESS_KEY="$BACKEND_STORAGE_KEY"
  container="$(az storage container show --account-name "$AZURE_STATE_ACCOUNT" --name "$AZURE_STATE_CONTAINER" --auth-mode key \
    --query '{name:name,publicAccess:properties.publicAccess}' -o json)"
fi
unset BACKEND_STORAGE_KEY
account=(--account-name "$AZURE_STATE_ACCOUNT" --container-name "$AZURE_STATE_CONTAINER" --auth-mode "$auth_mode")
recovery="$(az storage account blob-service-properties show --account-name "$AZURE_STATE_ACCOUNT" \
  --resource-group "$TF_VAR_resource_group" \
  --query '{versioning:isVersioningEnabled,blobSoftDelete:deleteRetentionPolicy,containerSoftDelete:containerDeleteRetentionPolicy}' -o json)"
if [[ "$OPERATION" == preflight ]]; then
  jq -c --arg mode "$auth_mode" '{authentication:$mode, expectedName:(.name == "tfstate"),
    publicAccess:(.publicAccess // "none")}' <<< "$container"
  jq -c '{versioning:(.versioning == true), blobSoftDelete:(.blobSoftDelete.enabled == true),
    containerSoftDelete:(.containerSoftDelete.enabled == true)}' <<< "$recovery"
fi
if ! jq -e '.name == "tfstate" and .publicAccess == null' <<< "$container" >/dev/null ||
   ! jq -e '.versioning and .blobSoftDelete.enabled and .containerSoftDelete.enabled' <<< "$recovery" >/dev/null; then
  echo 'State container privacy or backup controls failed verification.' >&2
  exit 1
fi

if [[ "$OPERATION" == preflight || "$STACK" == foundation ]]; then
  region="$(az account list-locations --query "[?name=='westindia'].displayName | [0]" -o tsv)"
  [[ -n "$region" ]] || { echo 'West India is unavailable to this subscription.' >&2; exit 1; }
  region_ok=true
  for entry in Microsoft.App/managedEnvironments Microsoft.DBforPostgreSQL/flexibleServers; do
    namespace="${entry%/*}"
    resource="${entry#*/}"
    locations="$(az provider show --namespace "$namespace" \
      --query "{registered:registrationState,locations:resourceTypes[?resourceType=='$resource'].locations | [0]}" -o json)"
    jq -c --arg provider "$entry" --arg region "$region" \
      '{provider:$provider,registration:.registered,westIndia:((.locations // []) | index($region) != null)}' <<< "$locations"
    if ! jq -e --arg region "$region" '.registered == "Registered" and ((.locations // []) | index($region) != null)' \
      <<< "$locations" >/dev/null; then
      region_ok=false
    fi
  done
  python3 scripts/azure/check-foundation-network.py
  if [[ "$region_ok" != true ]]; then
    echo 'West India resource provider prerequisites failed. Remote Terraform initialization is blocked.' >&2
    exit 1
  fi
fi
if [[ "$OPERATION" == preflight ]]; then
  printf '%s\n' "$container" "$storage" "$recovery"
  az storage blob list "${account[@]}" --num-results '*' \
    --query '[].{key:name,lease:properties.lease}' -o json
  exit 0
fi

key="$STACK.tfstate"
exists="$(az storage blob exists "${account[@]}" --name "$key" --query exists -o tsv)"
case "$exists" in
  true)
    metadata="$(az storage blob show "${account[@]}" --name "$key" -o json)"
    jq -e '.properties.lease.status == "unlocked" and .properties.lease.state == "available"' <<< "$metadata" >/dev/null || {
      echo "Existing $key is leased or its lease status could not be verified." >&2
      exit 1
    }
    ;;
  false)
    if [[ "$OPERATION" != plan || -n "${EXPECTED_STATE_LINEAGE:-}${EXPECTED_STATE_SERIAL:-}" ]]; then
      echo "Only the first plan may initialize absent state at $key." >&2
      exit 1
    fi
    ;;
  *) echo "Could not establish whether $key exists." >&2; exit 1 ;;
esac
if [[ "$OPERATION" == apply || "$OPERATION" == cleanup ]]; then
  [[ "${REVIEWED_PLAN_SHA256:-}" =~ ^[a-f0-9]{64}$ ]] || {
    echo "Apply requires the fingerprint from the reviewed plan and explicit spend approval." >&2
    exit 1
  }
fi

cleanup=false
if [[ "$OPERATION" == cleanup-plan || "$OPERATION" == cleanup ]]; then
  cleanup=true
  [[ "$STACK" == migration ]] || {
    echo "Cleanup supports only explicitly temporary, verified manual Container Apps jobs." >&2
    exit 1
  }
fi
if [[ "$OPERATION" == apply && "$STACK" == release ]]; then
  echo "Applying release starts application workloads and is outside this infrastructure-only workflow." >&2
  exit 1
fi

case "$STACK" in
  foundation)
    for setting in AZURE_NAME_PREFIX AZURE_DEPLOYMENT_PRINCIPAL_ID AZURE_NETWORK_CIDR AZURE_APPS_CIDR AZURE_PRIVATE_ENDPOINT_CIDR \
      AZURE_DATABASE_CIDR AZURE_DATABASE_SKU AZURE_DATABASE_ADMIN_LOGIN AZURE_DATABASE_PASSWORD_VERSION \
      AZURE_ALERT_EMAIL AZURE_MONTHLY_BUDGET AZURE_BUDGET_START_DATE; do
      suffix="$(printf '%s' "${setting#AZURE_}" | tr '[:upper:]' '[:lower:]')"
      tf_var="TF_VAR_$suffix"
      if [[ -z "${!tf_var:-}" ]]; then
        echo "Required repository configuration is missing: $setting" >&2
        missing_config=true
      fi
    done
    if [[ -z "${TF_VAR_database_admin_password:-}" ]]; then
      echo 'Required PostgreSQL secret is missing: AZURE_DATABASE_ADMIN_PASSWORD' >&2
      missing_config=true
    fi
    [[ "${missing_config:-false}" == false ]] || exit 1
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
export TF_DATA_DIR="$scratch/terraform"
tf=(terraform "-chdir=infrastructure/terraform/azure/$STACK")
"${tf[@]}" init -input=false -lockfile=readonly \
  "-backend-config=storage_account_name=$AZURE_STATE_ACCOUNT" \
  "-backend-config=container_name=$AZURE_STATE_CONTAINER" "-backend-config=key=$key" \
  "-backend-config=use_azuread_auth=$([[ "$auth_mode" == login ]] && echo true || echo false)"
check_serial() {
  jq -e --arg lineage "$EXPECTED_STATE_LINEAGE" --arg serial "$EXPECTED_STATE_SERIAL" \
    '.lineage == $lineage and (.serial | tostring) == $serial' >/dev/null || {
    echo 'Existing state does not match the reviewed lineage and serial.' >&2
    exit 1
  }
}

snapshot() {
  "${tf[@]}" state pull >"$scratch/state.json"
  "${tf[@]}" show -json "$scratch/state.json" >"$scratch/show.json"
}
snapshot
if [[ "$OPERATION" == plan && -z "${EXPECTED_STATE_LINEAGE:-}${EXPECTED_STATE_SERIAL:-}" ]]; then
  jq -e '(.resources | length) == 0 and (.outputs | length) == 0' "$scratch/state.json" >/dev/null || {
    echo 'The state already tracks resources or outputs. Supply its reviewed lineage and serial.' >&2
    exit 1
  }
  EXPECTED_STATE_LINEAGE="$(jq -er .lineage "$scratch/state.json")"
  EXPECTED_STATE_SERIAL="$(jq -er .serial "$scratch/state.json")"
fi
[[ "${EXPECTED_STATE_LINEAGE:-}" =~ ^[a-fA-F0-9-]{36}$ && "${EXPECTED_STATE_SERIAL:-}" =~ ^[0-9]+$ ]] || {
  echo 'Provide the state lineage and serial from the reviewed plan summary.' >&2
  exit 1
}
export EXPECTED_STATE_LINEAGE EXPECTED_STATE_SERIAL
check_serial <"$scratch/state.json"
approval_context="$scratch/context.json"
plan_args=()
if [[ "$cleanup" == true ]]; then
  ledger="$RUNNER_TEMP/infra-cleanup-source/verified-cleanup.json"
  python3 scripts/azure/infrastructure-safety.py cleanup-context "$ledger" "$scratch/show.json" >"$approval_context"
  if [[ "$(jq length "$approval_context")" == 0 ]]; then
    echo 'Verified temporary resources are already absent from state.' >> "$GITHUB_STEP_SUMMARY"
    exit 0
  fi
  plan_args+=(-destroy)
  while IFS= read -r address; do plan_args+=("-target=$address"); done < <(jq -r '.[].address' "$approval_context")
else
  printf '%s\n' "${TEMPORARY_ADDRESSES:-[]}" > "$approval_context"
fi

if ! "${tf[@]}" plan -input=false -lock-timeout=30s ${plan_args[@]+"${plan_args[@]}"} -out="$scratch/review.tfplan" >"$scratch/plan.log" 2>&1; then
  echo "Terraform plan failed for $STACK. Raw diagnostics were not published." >&2
  exit 1
fi

"${tf[@]}" show -json "$scratch/review.tfplan" >"$scratch/plan.json"
fingerprint="$(
  { printf '%s\n' "$GITHUB_SHA" "$STACK" "$EXPECTED_STATE_LINEAGE" "$EXPECTED_STATE_SERIAL" "$cleanup" "${CREATION_RUN:-}"
    jq -cS . "$approval_context"
    jq -cS 'del(.timestamp)' "$scratch/plan.json"
  } | shasum -a 256 | cut -d ' ' -f 1
)"
{
  printf '### Azure infrastructure · %s\n\n' "$STACK"
  printf 'Source commit: `%s`\n\nState lineage: `%s` · serial: `%s`\n\nPlan fingerprint: `%s`\n\n' \
    "$GITHUB_SHA" "$EXPECTED_STATE_LINEAGE" "$EXPECTED_STATE_SERIAL" "$fingerprint"
  printf '| Address | Actions | Proposed SKU or tier |\n|---|---|---|\n'
  jq -r '.resource_changes[]? | select(.change.actions != ["no-op"]) |
    [.address, (.change.actions | join(", ")), (.change.after |
      if type == "object" then (.sku_name // .sku // .account_tier // "") else "" end |
      if type == "string" then . else "" end)] | "| " + join(" | ") + " |"' "$scratch/plan.json"
} >> "$GITHUB_STEP_SUMMARY"

python3 scripts/azure/infrastructure-safety.py check-plan "$scratch/plan.json" "$approval_context"
[[ "$OPERATION" == apply || "$OPERATION" == cleanup ]] || exit 0
[[ "$fingerprint" == "$REVIEWED_PLAN_SHA256" ]] || {
  echo "Replanned changes differ from the approved fingerprint. Apply prohibited." >&2
  exit 1
}
"${tf[@]}" state pull | check_serial
if ! "${tf[@]}" apply -input=false -lock-timeout=30s "$scratch/review.tfplan" >"$scratch/apply.log" 2>&1; then
  echo "Terraform apply failed for $STACK. No cleanup record was produced; inspect Azure and state." >&2
  exit 1
fi
snapshot
jq -e --arg lineage "$EXPECTED_STATE_LINEAGE" '.lineage == $lineage' "$scratch/state.json" >/dev/null
if ! "${tf[@]}" plan -refresh-only -detailed-exitcode -input=false -lock-timeout=30s >"$scratch/verify.log" 2>&1; then
  echo 'Azure refresh found drift or failed after apply. Preserve all resources for diagnosis.' >&2
  exit 1
fi
python3 scripts/azure/infrastructure-safety.py verify "$scratch/plan.json" "$approval_context" "$scratch/show.json" "$scratch/state.json"
jq '{lineage,serial,resource_count:(.resources|length)}' "$scratch/state.json"
