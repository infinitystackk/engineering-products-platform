#!/usr/bin/env bash
set -euo pipefail
umask 077

operation="${PUBLISH_OPERATION:-plan-foundation-imports}"
case "$operation" in
  plan-foundation-imports|plan-foundation-refresh) ;;
  persist-foundation-imports)
    [[ "${REVIEWED_PLAN_SHA256:-}" =~ ^[a-f0-9]{64}$ &&
       "${APPROVED_IMPORT_PLAN_SHA256:-}" == "$REVIEWED_PLAN_SHA256" &&
       "${AZURE_FOUNDATION_RECOVERY_SHA:-}" == "$GITHUB_SHA" ]] || {
      echo 'Import persistence requires the approved protected-main SHA and exact reviewed import fingerprint.'
      exit 1
    }
    ;;
  *) exit 2 ;;
esac

review=infrastructure/terraform/azure/foundation-import-review.tf.txt
work="$(mktemp -d "$RUNNER_TEMP/foundation-import.XXXXXXXX")"
trap 'rm -rf -- "$work"' EXIT
verify_snapshot() {
  python3 scripts/azure/verify-foundation-snapshot.py > "$work/snapshot.json"
  jq -e '
    .etag == "\"0x8DF4E0B63A62ADB\"" and .serial == 4 and .managed_instances == 24
    and .lineage == "823bcc64-360c-83fd-a5ed-08788892e450"
    and .sha256 == "a42904bf7b8964b7f4a8ed077e1d0d1e4c23ea75ddf2b7c5fcf8ce98434da340"
  ' "$work/snapshot.json" >/dev/null
}
verify_snapshot

source_root=infrastructure/terraform/azure
cp -R "$source_root/foundation" "$source_root/modules" "$work/"
root="$work/foundation"
if [[ "$operation" != plan-foundation-refresh ]]; then
  cp -- "$review" "$root/reviewed-imports.tf"
  printf '%s\n' 'locals { recovery_resource_group_id = data.azurerm_resource_group.deployment.id }' >> "$root/reviewed-imports.tf"
fi
backend=()
if [[ "$operation" == persist-foundation-imports ]]; then
  unset ARM_ACCESS_KEY ARM_SAS_TOKEN
  backend=(-backend-config=storage_account_name=tfstaterk -backend-config=container_name=tfstate
           -backend-config=key=foundation.tfstate -backend-config=use_azuread_auth=true
           -backend-config=use_oidc=true -backend-config=use_cli=false)
else
  cp -- "$(jq -er .backup "$work/snapshot.json")" "$root/terraform.tfstate"
  chmod 600 "$root/terraform.tfstate"
  python3 - "$root/terraform.tf" <<'PY'
from pathlib import Path
import re
import sys

path = Path(sys.argv[1])
text, count = re.subn(r'^  backend "azurerm" \{[^{}]*^  \}\n', '', path.read_text(), flags=re.M)
if count != 1 or re.search(r'\b(?:backend|cloud)\s*["{]', text):
    sys.exit("Could not isolate the foundation copy from the remote backend")
path.write_text(text)
PY
fi

unset TF_CLI_ARGS TF_CLI_ARGS_init TF_CLI_ARGS_plan TF_DATA_DIR TF_WORKSPACE
if ! terraform -chdir="$root" init -input=false -lockfile=readonly ${backend[@]+"${backend[@]}"} >"$work/init.log" 2>&1; then
  echo 'Could not initialize the isolated Terraform copy. Raw diagnostics withheld.'
  exit 1
fi
plan_options=()
if [[ "$operation" == plan-foundation-refresh ]]; then
  plan_options=(-refresh-only)
else
  while IFS= read -r address; do plan_options+=("-target=$address"); done < <(sed -n 's/^  to = //p' "$review")
  [[ "${#plan_options[@]}" == 11 ]]
fi
if ! terraform -chdir="$root" plan -input=false -lock-timeout=30s -out="$work/plan" "${plan_options[@]}" >"$work/plan.log" 2>&1; then
  echo 'Terraform could not generate the foundation review plan. Raw diagnostics withheld.'
  exit 1
fi
terraform -chdir="$root" show -json "$work/plan" >"$work/plan.json" 2>"$work/show.log"
if [[ "$operation" == plan-foundation-refresh ]]; then
  verify_snapshot
  python3 scripts/azure/check-foundation-import-plan.py review-refresh "$work/plan.json"
  refresh_fingerprint="$(
    {
      printf '%s\n' "$GITHUB_SHA"
      jq -cS '{etag,lineage,serial,sha256}' "$work/snapshot.json"
      jq -cS '{resource_drift: (.resource_drift // [] | sort_by(.address)), output_changes: (.output_changes // {})}' "$work/plan.json"
    } | shasum -a 256 | cut -d ' ' -f 1
  )"
  printf 'Read-only refresh evidence SHA-256: %s\n' "$refresh_fingerprint"
  exit 0
fi
scope="/subscriptions/$ARM_SUBSCRIPTION_ID/resourceGroups/$TF_VAR_resource_group"
if ! python3 scripts/azure/check-foundation-import-plan.py "$work/plan.json" "$review" "$scope" >"$work/review.txt"; then
  cat "$work/review.txt"
  exit 1
fi
cat "$work/review.txt" | tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"
verify_snapshot
fingerprint="$(
  {
    printf '%s\n' "$GITHUB_SHA"
    jq -cS '{etag,lineage,serial,sha256}' "$work/snapshot.json"
    jq -cS '[.resource_changes[] | select(.change.importing != null)
      | {address, change}] | sort_by(.address)' "$work/plan.json"
    cat "$work/review.txt"
  } | shasum -a 256 | cut -d ' ' -f 1
)"
printf 'Verified 11 exact imports, zero resource mutations, and only reviewed state normalizations.\nImport fingerprint: %s\n' "$fingerprint" |
  tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"
[[ "$operation" == persist-foundation-imports ]] || exit 0
[[ "$fingerprint" == "$REVIEWED_PLAN_SHA256" ]] || {
  echo 'The re-planned imports do not match the approved fingerprint.'
  exit 1
}
if ! terraform -chdir="$root" apply -input=false -lock-timeout=30s "$work/plan" >"$work/apply.log" 2>&1; then
  echo 'Import persistence failed. Inspect the current snapshot before attempting recovery.'
  exit 1
fi
python3 scripts/azure/verify-foundation-snapshot.py >"$work/after.json"
python3 scripts/azure/check-foundation-import-plan.py verify-state \
  "$(jq -er .backup "$work/after.json")" "$review" "$scope"
echo 'Verified all eleven imported addresses in the updated remote snapshot.'
