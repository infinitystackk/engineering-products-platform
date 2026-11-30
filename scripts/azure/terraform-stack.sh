#!/usr/bin/env bash
set -euo pipefail

stack="${1:?stack required}"
operation="${2:?operation required}"
case "$stack" in foundation|migration|release) ;; *) exit 2 ;; esac
case "$operation" in plan|apply|output|review|apply-reviewed) ;; *) exit 2 ;; esac
shift 2
dir="infrastructure/terraform/azure/$stack"
tf=(terraform "-chdir=$dir")

if [[ "$operation" == review || "$operation" == apply-reviewed ]]; then
  [[ "$stack" == migration || "$stack" == release ]]
  [[ "$AZURE_STATE_ACCOUNT" == tfstaterk && "$AZURE_STATE_CONTAINER" == tfstate ]]
  [[ "${CANDIDATE_RUN:-}" =~ ^[0-9]+$ && "$GITHUB_SHA" =~ ^[a-f0-9]{40}$ ]]
  expected_lineage="${EXPECTED_STATE_LINEAGE:-}"
  expected_serial="${EXPECTED_STATE_SERIAL:-}"
  if [[ "$operation" == apply-reviewed || -n "$expected_lineage$expected_serial" ]]; then
    if [[ ! "$expected_lineage" =~ ^[a-f0-9-]{36}$ || ! "$expected_serial" =~ ^(0|[1-9][0-9]*)$ ]]; then
      echo 'Provide the reviewed state lineage and serial together.' >&2
      exit 1
    fi
  fi
  if [[ "$operation" == apply-reviewed ]]; then
    if [[ ! "${REVIEWED_PLAN_SHA256:-}" =~ ^[a-f0-9]{64}$ ]]; then
      echo 'Apply requires the fingerprint from the reviewed application plan.' >&2
      exit 1
    fi
  fi
  if [[ -n "$expected_lineage" ]]; then
    exists="$(az storage blob exists --account-name "$AZURE_STATE_ACCOUNT" --container-name "$AZURE_STATE_CONTAINER" \
      --name "$stack.tfstate" --auth-mode login --query exists --output tsv --only-show-errors)"
    if [[ "$exists" != true ]]; then
      echo "The reviewed state at $stack.tfstate does not exist." >&2
      exit 1
    fi
  fi
  umask 077
  scratch="$(mktemp -d "${RUNNER_TEMP:?}/app-$stack.XXXXXXXX")"
  trap 'rm -rf -- "$scratch"' EXIT
  export TF_DATA_DIR="$scratch/terraform"
fi

"${tf[@]}" init -input=false -no-color -lockfile=readonly \
  "-backend-config=storage_account_name=$AZURE_STATE_ACCOUNT" \
  "-backend-config=container_name=$AZURE_STATE_CONTAINER" \
  "-backend-config=key=$stack.tfstate" >&2

inspect_migration_dependencies() {
  [[ -n "${ARM_SUBSCRIPTION_ID:-}" && -n "${TF_VAR_resource_group:-}" && -n "${TF_VAR_name_prefix:-}" ]] || return 0
  local scope="/subscriptions/$ARM_SUBSCRIPTION_ID/resourceGroups/$TF_VAR_resource_group/providers"
  local prefix="$TF_VAR_name_prefix" dependency label resource result
  for dependency in \
    "Container Apps environment|Microsoft.App/managedEnvironments/$prefix-apps" \
    "PostgreSQL server|Microsoft.DBforPostgreSQL/flexibleServers/$prefix-pg" \
    "Container Registry|Microsoft.ContainerRegistry/registries/${prefix}acr" \
    "Migration Key Vault|Microsoft.KeyVault/vaults/$prefix-migration-kv" \
    "Migration managed identity|Microsoft.ManagedIdentity/userAssignedIdentities/$prefix-migration"; do
    label="${dependency%%|*}"
    resource="${dependency#*|}"
    if az resource show --ids "$scope/$resource" --query id -o tsv --only-show-errors > /dev/null 2>"$scratch/arm-error"; then
      result=present
    elif grep -Eiq 'AuthorizationFailed|Forbidden|AccessDenied' "$scratch/arm-error"; then
      result='access denied'
    elif grep -Eiq 'ResourceNotFound|ParentResourceNotFound|ResourceGroupNotFound|status code: 404' "$scratch/arm-error"; then
      result='not found'
    else
      result='could not be verified'
    fi
    printf 'Migration dependency: %s · %s\n' "$label" "$result" >&2
  done
}

case "$operation" in
  review|apply-reviewed)
    "${tf[@]}" state pull > "$scratch/state.json"
    if [[ -z "$expected_lineage" ]]; then
      jq -e '.resources == [] and .outputs == {}' "$scratch/state.json" >/dev/null || {
        echo 'Application state is populated. Provide its reviewed lineage and serial.' >&2
        exit 1
      }
      expected_lineage="$(jq -er '.lineage | select(test("^[a-f0-9-]{36}$"))' "$scratch/state.json")"
      expected_serial="$(jq -er '.serial | select(type == "number" and . >= 0)' "$scratch/state.json")"
    fi
    check_state() {
      jq -e --arg lineage "$expected_lineage" --arg serial "$expected_serial" \
        '.lineage == $lineage and (.serial | tostring) == $serial' >/dev/null || {
        echo 'Application state does not match the reviewed lineage and serial.' >&2
        exit 1
      }
    }
    check_state < "$scratch/state.json"
    if ! "${tf[@]}" plan -json -input=false -lock-timeout=120s -out="$scratch/review.tfplan" > "$scratch/plan.log" 2>&1; then
      jq -Rr -f scripts/azure/plan-errors.jq "$scratch/plan.log" >&2
      if [[ "$stack" == migration && "$operation" == review ]]; then
        inspect_migration_dependencies
      fi
      echo "Terraform planning failed for $stack. Input values and raw provider diagnostics were withheld." >&2
      exit 1
    fi
    "${tf[@]}" show -json "$scratch/review.tfplan" > "$scratch/plan.json"
    jq -e --arg stack "$stack" '
      (if $stack == "migration" then ["azurerm_container_app_job.migration"]
       else ["azurerm_container_app.api", "azurerm_container_app.web"] end) as $allowed |
      .errored == false and .complete == true and ((.resource_drift // []) | length) == 0 and
      all(.resource_changes[]?;
        . as $resource | $resource.change.actions as $actions |
        ($resource.previous_address == null and $resource.deposed == null and $resource.change.importing == null) and
        ($actions == ["no-op"] or ($resource.mode == "data" and $actions == ["read"]) or
          ($resource.mode == "managed" and ($allowed | index($resource.address)) != null and
            ($actions == ["create"] or $actions == ["update"]))))' \
      "$scratch/plan.json" >/dev/null || {
      echo "The $stack plan includes drift, an incomplete plan, or actions outside the application allowlist." >&2
      exit 1
    }
    fingerprint="$(
      { printf '%s\n' "$GITHUB_SHA" "$stack" "$CANDIDATE_RUN" "$expected_lineage" "$expected_serial"
        jq -cS -f scripts/azure/canonical-plan.jq "$scratch/plan.json"
      } | shasum -a 256 | cut -d ' ' -f 1
    )"
    {
      printf '### Azure application · %s\n\nSource commit: `%s` · Candidate run: `%s`\n\n' "$stack" "$GITHUB_SHA" "$CANDIDATE_RUN"
      printf 'State lineage: `%s` · serial: `%s`\n\nPlan fingerprint: `%s`\n\n' \
        "$expected_lineage" "$expected_serial" "$fingerprint"
      jq -r '.resource_changes[]? | select(.mode != "data" and .change.actions != ["no-op"]) |
        "- `" + .address + "` · " + (.change.actions | join(", "))' "$scratch/plan.json"
    } | tee -a "${GITHUB_STEP_SUMMARY:?}"
    [[ "$operation" == apply-reviewed ]] || exit 0
    if [[ "$fingerprint" != "$REVIEWED_PLAN_SHA256" ]]; then
      echo "The $stack plan fingerprint differs from the reviewed plan. Apply prohibited." >&2
      exit 1
    fi
    "${tf[@]}" state pull | check_state
    if ! "${tf[@]}" apply -input=false -lock-timeout=120s "$scratch/review.tfplan" > "$scratch/apply.log" 2>&1; then
      echo "Terraform Apply failed for $stack. Inspect Azure and the current state before retrying." >&2
      exit 1
    fi
    "${tf[@]}" state pull | jq -e --arg lineage "$expected_lineage" '.lineage == $lineage' >/dev/null
    printf 'Terraform applied the reviewed %s plan.\n' "$stack" | tee -a "$GITHUB_STEP_SUMMARY"
    ;;
  plan)
    "${tf[@]}" plan -input=false -no-color -lock-timeout=120s
    ;;
  apply)
    umask 077
    plan="$(mktemp "$RUNNER_TEMP/$stack.XXXXXXXX")"
    trap 'rm -f "$plan"' EXIT
    "${tf[@]}" plan -input=false -no-color -lock-timeout=120s -out="$plan"
    # Avoid accidental deletes/replacements of production resources on routine deployment.
    "${tf[@]}" show -json "$plan" |
      jq -e 'all(.resource_changes[]?; (.change.actions | index("delete")) == null)' >/dev/null
    "${tf[@]}" apply -input=false -no-color -lock-timeout=120s "$plan"
    ;;
  output)
    "${tf[@]}" output -no-color "$@"
    ;;
esac
