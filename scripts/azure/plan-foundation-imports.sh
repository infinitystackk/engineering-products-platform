#!/usr/bin/env bash
set -euo pipefail
umask 077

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
cp -- "$(jq -er .backup "$work/snapshot.json")" "$root/terraform.tfstate"
chmod 600 "$root/terraform.tfstate"
cp -- "$review" "$root/reviewed-imports.tf"
printf '%s\n' 'locals { recovery_resource_group_id = data.azurerm_resource_group.deployment.id }' >> "$root/reviewed-imports.tf"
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

unset TF_CLI_ARGS TF_CLI_ARGS_init TF_CLI_ARGS_plan TF_DATA_DIR TF_WORKSPACE
if ! terraform -chdir="$root" init -input=false -lockfile=readonly >"$work/init.log" 2>&1; then
  echo 'Could not initialize the isolated Terraform copy. Raw diagnostics withheld.'
  exit 1
fi
targets=()
while IFS= read -r address; do targets+=("-target=$address"); done < <(sed -n 's/^  to = //p' "$review")
[[ "${#targets[@]}" == 11 ]]
if ! terraform -chdir="$root" plan -input=false -out="$work/plan" "${targets[@]}" >"$work/plan.log" 2>&1; then
  echo 'Terraform could not generate an import plan. Raw diagnostics withheld.'
  exit 1
fi
terraform -chdir="$root" show -json "$work/plan" >"$work/plan.json" 2>"$work/show.log"
scope="/subscriptions/$ARM_SUBSCRIPTION_ID/resourceGroups/$TF_VAR_resource_group"
python3 scripts/azure/check-foundation-import-plan.py "$work/plan.json" "$review" "$scope"
verify_snapshot
echo 'Verified 11 imports and zero resource mutations in the isolated plan. No imports persisted.'
